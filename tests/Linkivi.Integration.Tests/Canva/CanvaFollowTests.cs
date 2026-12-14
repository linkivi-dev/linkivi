using Linkivi.Canva;
using Linkivi.Playlists;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Canva.CanvaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;

namespace Linkivi.Integration.Tests.Canva;

/// <summary>
/// « Mise à jour automatique » (applications.md, rule 101), with the fake Canva: a design changed in Canva is exported again on its own and its
/// list waits for « Publier »; the owner turns it off for the whole company in Réglages › Applications.
/// </summary>
public class CanvaFollowTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_design_changed_in_Canva_is_exported_again_on_its_own_and_the_list_waits_for_publish()
    {
        await using var host = CanvaAccountTests.CanvaHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(owner, "Bienvenue");
        await ReadyAsync(owner);
        using var _ = await AddDesignAsync(owner, id, await VersionAsync(host, horizon, id), "fake-welcome");
        await FinishedAsync(host, horizon);
        var item = Assert.Single(await ItemsAsync(host, horizon, id));
        await PublishAsync(host, horizon, id);
        var settings = await PageAsync(owner, "/settings/apps");
        var unchanged = await RunAsync(host, horizon);
        var quiet = (await FinishedAsync(host, horizon)).Count;

        host.Service<FakeCanvaDesigns>().Change("fake-welcome", FakeCanvaCatalog.Changed.AddDays(3));
        await RunAsync(host, horizon);
        var exports = await FinishedAsync(host, horizon);
        var after = Applications.ReadCanva(item.Application, Assert.Single(await ItemsAsync(host, horizon, id)).Settings)!;
        var playlist = await PlaylistAsync(host, horizon, id);
        var window = await PageAsync(owner, $"/playlists/{id}?content={item.Id}");
        await RunAsync(host, horizon);
        var again = (await FinishedAsync(host, horizon)).Count;

        Assert.Contains("data-canva-auto=\"on\"", settings, StringComparison.Ordinal);
        Assert.Contains("Mise à jour automatique", settings, StringComparison.Ordinal);
        Assert.Equal(1, unchanged);
        Assert.Equal(1, quiet);
        Assert.Equal(2, exports.Count(e => e.DesignId == "fake-welcome"));
        Assert.Equal((6, null, true, FakeCanvaCatalog.Changed.AddDays(3)), (after.Pages.Count, after.UpdateId, after.AutoUpdated, after.DesignUpdatedAt));
        Assert.NotEqual(playlist.PublishedRevision, playlist.DraftRevision);
        Assert.Contains("Mis à jour automatiquement le ", window, StringComparison.Ordinal);
        Assert.Equal(2, again);
    }

    [Fact]
    public async Task Turned_off_in_the_settings_a_changed_design_waits_for_update_from_Canva()
    {
        await using var host = CanvaAccountTests.CanvaHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(owner, "Bienvenue");
        await ReadyAsync(owner);
        using var _ = await AddDesignAsync(owner, id, await VersionAsync(host, horizon, id), "fake-welcome");
        await FinishedAsync(host, horizon);

        using var off = await PostAsync(owner, "/settings/apps", "apps", ("canva-auto", "off"));
        var settings = await PageAsync(owner, "/settings/apps");
        host.Service<FakeCanvaDesigns>().Change("fake-welcome", FakeCanvaCatalog.Changed.AddDays(3));
        var followed = await RunAsync(host, horizon);
        var exports = await FinishedAsync(host, horizon);
        using var reinstall = await InstallAsync(owner);
        var back = await PageAsync(owner, "/settings/apps");

        Assert.Contains("data-canva-auto=\"off\"", settings, StringComparison.Ordinal);
        Assert.Contains("Désactivée : utilisez « Mettre à jour depuis Canva »", settings, StringComparison.Ordinal);
        Assert.Equal(0, followed);
        Assert.Single(exports);
        Assert.Contains("data-canva-auto=\"on\"", back, StringComparison.Ordinal);
    }

    /// <summary>Forgets what Canva said of the designs, as 10 minutes later, then runs « Mise à jour automatique » once.</summary>
    private static async Task<int> RunAsync(Accounts.AccountsHost host, Guid organization)
    {
        await InCanvaAsync(host, organization, db => db.DesignChecks.ExecuteDeleteAsync(Ct));
        return await host.Service<CanvaAutoUpdater>().RunAsync(Ct);
    }
}
