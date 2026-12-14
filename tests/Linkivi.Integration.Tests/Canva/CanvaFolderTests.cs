using Linkivi.Playlists;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Canva.CanvaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;

namespace Linkivi.Integration.Tests.Canva;

/// <summary>
/// The folders of the Canva projects in « Ajouter un design Canva » (applications.md, rule 100), with the fake Canva: the top, a folder and
/// the way back, the folder open last time, a search in every design, and an account connected before the folders.
/// </summary>
public class CanvaFolderTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_add_window_opens_the_folders_then_the_one_open_last_time_and_a_search_looks_in_every_design()
    {
        await using var host = CanvaAccountTests.CanvaHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(owner, "Bienvenue");
        await ReadyAsync(owner);

        var top = await PageAsync(owner, $"/playlists/{id}?add=canva");
        var inside = await PageAsync(owner, $"/playlists/{id}?add=canva&folder=fake-folder-events%2Ffake-folder-fairs");
        var remembered = await PageAsync(owner, $"/playlists/{id}?add=canva");
        var search = await PageAsync(owner, $"/playlists/{id}?add=canva&q=Rapport");
        var gone = await PageAsync(owner, $"/playlists/{id}?add=canva&folder=deleted-folder");
        using var _ = await AddDesignAsync(owner, id, await VersionAsync(host, horizon, id), "fake-safety", "&folder=fake-folder-communication");
        await FinishedAsync(host, horizon);
        var added = Applications.ReadCanva(Applications.Canva, Assert.Single(await ItemsAsync(host, horizon, id)).Settings)!;

        Assert.Contains("data-canva-folder=\"fake-folder-communication\"", top, StringComparison.Ordinal);
        Assert.Contains("data-canva-folder=\"fake-folder-events\"", top, StringComparison.Ordinal);
        Assert.Contains("Designs hors dossier", top, StringComparison.Ordinal);
        Assert.Contains("value=\"fake-figures\"", top, StringComparison.Ordinal);
        Assert.DoesNotContain("value=\"fake-report\"", top, StringComparison.Ordinal);
        Assert.Contains("<b>Salons</b>", inside, StringComparison.Ordinal);
        Assert.Contains("folder=fake-folder-events\"", inside, StringComparison.Ordinal);
        Assert.Contains("value=\"fake-year\"", inside, StringComparison.Ordinal);
        Assert.DoesNotContain("value=\"fake-figures\"", inside, StringComparison.Ordinal);
        Assert.Contains("<b>Salons</b>", remembered, StringComparison.Ordinal);
        Assert.DoesNotContain("data-canva-path", search, StringComparison.Ordinal);
        Assert.Contains("value=\"fake-report\"", search, StringComparison.Ordinal);
        Assert.Contains("<b>Tous les projets</b>", gone, StringComparison.Ordinal);
        Assert.Equal("fake-safety", added.DesignId);
    }

    [Fact]
    public async Task An_account_connected_before_the_folders_shows_every_design_and_asks_to_reconnect_once()
    {
        await using var host = CanvaAccountTests.CanvaHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(owner, "Bienvenue");
        await ReadyAsync(owner);
        await InCanvaAsync(host, horizon, db => db.Accounts.ExecuteUpdateAsync(a => a.SetProperty(x => x.ReadsFolders, false), Ct));

        var before = await PageAsync(owner, $"/playlists/{id}?add=canva");
        await ConnectAsync(owner);
        var after = await PageAsync(owner, $"/playlists/{id}?add=canva");

        Assert.Contains("data-canva-folders=\"reconnect\"", before, StringComparison.Ordinal);
        Assert.Contains("reconnectez le compte une fois", before, StringComparison.Ordinal);
        Assert.Contains("value=\"fake-report\"", before, StringComparison.Ordinal);
        Assert.DoesNotContain("data-canva-path", before, StringComparison.Ordinal);
        Assert.DoesNotContain("data-canva-folders=\"reconnect\"", after, StringComparison.Ordinal);
        Assert.Contains("data-canva-path", after, StringComparison.Ordinal);
    }
}
