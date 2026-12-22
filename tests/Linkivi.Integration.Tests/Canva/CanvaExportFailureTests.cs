using Linkivi.Organizations.Billing;
using Linkivi.Canva;
using Linkivi.Canva.Contracts;
using Linkivi.Organizations.Contracts;
using Linkivi.Playlists;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OfferLimitSteps;
using static Linkivi.Integration.Tests.Canva.CanvaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Canva;

/// <summary>
/// A design whose export fails, or that is never added (applications.md, rules 89 and 90, edge cases): the row says it, the screens skip it,
/// and nothing is exported for a content that was not added.
/// </summary>
public class CanvaExportFailureTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_export_refused_by_Canva_is_said_on_the_row_and_the_screens_skip_the_content()
    {
        await using var host = CanvaAccountTests.CanvaHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(owner, "Bienvenue");
        await ReadyAsync(owner);
        host.Service<FakeCanvaDesigns>().RefusesExports = true;

        using var _ = await AddDesignAsync(owner, id, await VersionAsync(host, horizon, id), "fake-welcome");
        var export = Assert.Single(await FinishedAsync(host, horizon));
        var item = Assert.Single(await ItemsAsync(host, horizon, id));
        var row = await PageAsync(owner, $"/playlists/{id}");
        var (_, token) = await PairAsync(host, owner, "Accueil 1", zone, id);
        await PublishScreensAsync(owner);
        var shown = (await StateAsync(Device(host, token))).Images;

        Assert.Equal((CanvaExportState.Failed, CanvaExportProblem.Refused), (export.State, export.Problem));
        Assert.Empty(Applications.ReadCanva(item.Application, item.Settings)!.Pages);
        Assert.Contains("Export refusé par Canva", row, StringComparison.Ordinal);
        Assert.DoesNotContain("Exporté le", row, StringComparison.Ordinal);
        Assert.Empty(shown);
    }

    [Fact]
    public async Task A_video_design_too_long_for_the_offer_is_said_on_the_row_and_after_a_copy_into_the_library()
    {
        await using var host = CanvaAccountTests.CanvaHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await OnPlanAsync(host, horizon, Plan.Essential);
        await LimitsAsync(host, horizon, essential: new PlanLimits(500, 0, 20));
        var owner = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(owner, "Bienvenue");
        await ReadyAsync(owner);

        using var _ = await AddDesignAsync(owner, id, await VersionAsync(host, horizon, id), "fake-figures");
        using var __ = await PostAsync(owner, "/media/canva?open=fake-figures", "copy-canva");
        var exports = await FinishedAsync(host, horizon);
        var row = await PageAsync(owner, $"/playlists/{id}");
        var window = await PageAsync(owner, $"/playlists/{id}?content={Assert.Single(await ItemsAsync(host, horizon, id)).Id}");
        var copied = await PageAsync(owner, "/media/canva?open=fake-figures");

        Assert.All(exports, e => Assert.Equal((CanvaExportState.Failed, CanvaExportProblem.TooLong), (e.State, e.Problem)));
        Assert.Equal(2, exports.Count);
        Assert.Contains("Vidéo trop longue pour votre offre", row, StringComparison.Ordinal);
        Assert.Contains("Passer à Pro", window, StringComparison.Ordinal);
        Assert.Contains("Copie impossible", copied, StringComparison.Ordinal);
        Assert.Contains("Rien n’a été copié.", copied, StringComparison.Ordinal);
        Assert.Contains("Passer à Pro", copied, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_design_not_added_is_never_exported_and_a_viewer_adds_nothing()
    {
        await using var host = CanvaAccountTests.CanvaHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync("lucas@horizon-sa.test", "Lucas"), MemberRole.Viewer);
        var owner = await host.SignedInClientAsync(Owner);
        var viewer = await host.SignedInClientAsync("lucas@horizon-sa.test");
        var id = await CreateAsync(owner, "Bienvenue");
        await ReadyAsync(owner);
        var stale = await VersionAsync(host, horizon, id);
        using var first = await AddDesignAsync(owner, id, stale, "fake-week");

        var changed = await TextAsync(await AddDesignAsync(owner, id, stale, "fake-welcome"));
        using var _ = await AddDesignAsync(viewer, id, await VersionAsync(host, horizon, id), "fake-welcome");
        var exports = await FinishedAsync(host, horizon);

        Assert.Contains("Cette liste a changé", changed, StringComparison.Ordinal);
        Assert.Equal("fake-week", Assert.Single(exports).DesignId);
        Assert.Equal("fake-week", Applications.ReadCanva(Applications.Canva, Assert.Single(await ItemsAsync(host, horizon, id)).Settings)!.DesignId);
    }

    [Fact]
    public async Task Two_pages_asking_Canva_at_once_spend_the_refresh_token_once()
    {
        await using var host = CanvaAccountTests.CanvaHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(owner, "Bienvenue");
        await ReadyAsync(owner);

        var pages = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => PageAsync(owner, $"/playlists/{id}?add=canva")));
        var account = await InCanvaAsync(host, horizon, db => db.Accounts.AsNoTracking().SingleAsync(Ct));

        Assert.All(pages, p => Assert.Contains("4 designs", p, StringComparison.Ordinal));
        Assert.Equal(1, host.Service<FakeCanvaDesigns>().Refreshed);
        Assert.Null(account.LostAt);
    }
}
