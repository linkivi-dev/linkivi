using System.Net;
using Linkivi.Canva.Contracts;
using Linkivi.Playlists;
using Linkivi.Screens.Player;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Canva.CanvaSteps;
using static Linkivi.Integration.Tests.Media.MediaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Canva;

/// <summary>
/// A Canva design added to a list (applications.md, rules 88 to 93; ADR 0036), with the fake Canva: the add window, the export in the
/// background, its pages kept out of the library, the row, and what the screens receive.
/// </summary>
public class CanvaDesignTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_design_is_exported_in_the_background_and_its_pages_shown_by_the_screens()
    {
        await using var host = CanvaAccountTests.CanvaHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(owner, "Bienvenue");
        var notInstalled = await PageAsync(owner, $"/playlists/{id}");
        await ReadyAsync(owner);

        var column = await PageAsync(owner, $"/playlists/{id}");
        var window = await PageAsync(owner, $"/playlists/{id}?add=canva");
        var searched = await PageAsync(owner, $"/playlists/{id}?add=canva&q=f%C3%AAtes");
        var videos = await PageAsync(owner, $"/playlists/{id}?add=canva&type=video");
        var nothing = await TextAsync(await AddDesignAsync(owner, id, await VersionAsync(host, horizon, id), ""));
        var revision = (await PlaylistAsync(host, horizon, id)).DraftRevision;
        using var added = await AddDesignAsync(owner, id, await VersionAsync(host, horizon, id), "fake-welcome");
        var export = Assert.Single(await FinishedAsync(host, horizon));
        var item = Assert.Single(await ItemsAsync(host, horizon, id));
        var settings = Applications.ReadCanva(item.Application, item.Settings)!;
        var row = await PageAsync(owner, $"/playlists/{id}");
        var pages = await InMediaAsync(host, horizon, db => db.Items.Where(i => settings.Pages.Contains(i.Id)).ToListAsync(Ct));
        var library = await PageAsync(owner, "/media");
        var (_, token) = await PairAsync(host, owner, "Accueil 1", zone, id);
        await PublishScreensAsync(owner);
        var device = Device(host, token);
        var shown = (await StateAsync(device)).Images;
        using var first = await device.GetAsync(new Uri(shown[0].Url, UriKind.Relative), Ct);

        Assert.DoesNotContain("data-app=\"canva\"", notInstalled, StringComparison.Ordinal);
        Assert.Contains("data-app=\"canva\"", column, StringComparison.Ordinal);
        Assert.Contains("Choisir un design Canva", window, StringComparison.Ordinal);
        Assert.Contains("4 designs", window, StringComparison.Ordinal);
        Assert.Contains("Bienvenue au Siège", window, StringComparison.Ordinal);
        Assert.Contains("Présentation · 6 pages · paysage", window, StringComparison.Ordinal);
        Assert.Contains("Pas au format des écrans", window, StringComparison.Ordinal);
        Assert.Contains("1 design", searched, StringComparison.Ordinal);
        Assert.Contains("Belles fêtes", searched, StringComparison.Ordinal);
        Assert.DoesNotContain("Bienvenue au Siège", searched, StringComparison.Ordinal);
        Assert.Contains("Chiffres du trimestre", videos, StringComparison.Ordinal);
        Assert.DoesNotContain("Rapport annuel 2026", videos, StringComparison.Ordinal);
        Assert.Contains("Choisissez un design.", nothing, StringComparison.Ordinal);
        Assert.Equal($"/playlists/{id}?prepare={item.Id}", added.Headers.Location?.PathAndQuery);
        Assert.Equal((CanvaExportState.Done, CanvaExportProblem.None, 6), (export.State, export.Problem, export.Pages.Count));
        Assert.Equal((Applications.Canva, 60, "Bienvenue au Siège", 6), (item.Application, item.DurationSeconds, settings.Title, settings.Pages.Count));
        Assert.NotNull(settings.ExportedAt);
        Assert.Equal(revision + 2, (await PlaylistAsync(host, horizon, id)).DraftRevision);
        Assert.Contains("6 pages", row, StringComparison.Ordinal);
        Assert.Contains("10 s chacune", row, StringComparison.Ordinal);
        Assert.Contains("Exporté le", row, StringComparison.Ordinal);
        Assert.Equal(6, pages.Count);
        Assert.All(pages, p => Assert.True(p.Attached));
        Assert.DoesNotContain("Bienvenue au Siège 1", library, StringComparison.Ordinal);
        Assert.Equal(6, shown.Count);
        Assert.Equal(settings.Pages.Select(p => $"{PlayerEndpoints.Prefix}/media/{p:D}"), shown.Select(s => s.Url));
        Assert.All(shown, s => Assert.Equal((10, false, "fade", "blur"), (s.DurationSeconds, s.Video, s.Transition, s.Background)));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal("image/png", first.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task A_video_design_becomes_one_video_that_leaves_the_screens_once_Canva_is_uninstalled()
    {
        await using var host = CanvaAccountTests.CanvaHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(owner, "Bienvenue");
        await ReadyAsync(owner);

        using var _ = await AddDesignAsync(owner, id, await VersionAsync(host, horizon, id), "fake-figures");
        var export = Assert.Single(await FinishedAsync(host, horizon));
        var item = Assert.Single(await ItemsAsync(host, horizon, id));
        var settings = Applications.ReadCanva(item.Application, item.Settings)!;
        var row = await PageAsync(owner, $"/playlists/{id}");
        var (_, token) = await PairAsync(host, owner, "Accueil 1", zone, id);
        await PublishScreensAsync(owner);
        var device = Device(host, token);
        var shown = Assert.Single((await StateAsync(device)).Images);
        using var __ = await PostAsync(owner, "/settings/apps?uninstall=canva", "uninstall-app", ("app", "canva"));
        await PublishScreensAsync(owner);
        var after = (await StateAsync(device)).Images;

        Assert.Equal((CanvaExportState.Done, true, 1, 13), (export.State, export.IsVideo, export.Pages.Count, export.VideoSeconds));
        Assert.Equal((true, 13, 13), (settings.IsVideo, settings.VideoSeconds, item.DurationSeconds));
        Assert.Contains("Animé", row, StringComparison.Ordinal);
        Assert.Equal((true, 13, 0, "black"), (shown.Video, shown.DurationSeconds, shown.Volume, shown.Background));
        Assert.Empty(after);
    }

    [Fact]
    public async Task Without_an_account_with_Canva_down_or_with_the_access_withdrawn_the_window_says_so_and_nothing_is_added()
    {
        await using var host = CanvaAccountTests.CanvaHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync("paul@horizon-sa.test", "Paul"), Linkivi.Organizations.Contracts.MemberRole.Editor);
        var owner = await host.SignedInClientAsync(Owner);
        var editor = await host.SignedInClientAsync("paul@horizon-sa.test");
        var id = await CreateAsync(owner, "Bienvenue");
        using var _ = await InstallAsync(owner);
        var fake = host.Service<Linkivi.Canva.FakeCanvaDesigns>();

        var none = await PageAsync(owner, $"/playlists/{id}?add=canva");
        var noneEditor = await PageAsync(editor, $"/playlists/{id}?add=canva");
        await ConnectAsync(owner);
        fake.Down = true;
        var down = await PageAsync(owner, $"/playlists/{id}?add=canva");
        var downAdd = await TextAsync(await AddDesignAsync(owner, id, await VersionAsync(host, horizon, id), "fake-welcome"));
        fake.Down = false;
        var gone = await TextAsync(await AddDesignAsync(owner, id, await VersionAsync(host, horizon, id), "fake-deleted"));
        fake.Lost = true;
        var lost = await PageAsync(owner, $"/playlists/{id}?add=canva");
        var lostEditor = await PageAsync(editor, $"/playlists/{id}?add=canva");
        var settings = await PageAsync(owner, "/settings/apps");
        fake.Lost = false;
        await ConnectAsync(owner);
        var back = await PageAsync(owner, $"/playlists/{id}?add=canva");

        Assert.Contains("Aucun compte Canva connecté", none, StringComparison.Ordinal);
        Assert.Contains("Connecter le compte Canva", none, StringComparison.Ordinal);
        Assert.Contains("Demandez à un administrateur de connecter le compte Canva.", noneEditor, StringComparison.Ordinal);
        Assert.Contains("Canva ne répond pas. Vos designs ne peuvent pas être lus", down, StringComparison.Ordinal);
        Assert.Contains("Canva ne répond pas. Rien n’a été ajouté", downAdd, StringComparison.Ordinal);
        Assert.Contains("Ce design n’est plus dans le compte Canva.", gone, StringComparison.Ordinal);
        Assert.Contains("Compte Canva à reconnecter", lost, StringComparison.Ordinal);
        Assert.Contains("href=\"/canva/connect\"", lost, StringComparison.Ordinal);
        Assert.Contains("Demandez à un administrateur de reconnecter le compte Canva.", lostEditor, StringComparison.Ordinal);
        Assert.Contains("À reconnecter", settings, StringComparison.Ordinal);
        Assert.Contains("4 designs", back, StringComparison.Ordinal);
        Assert.Empty(await ItemsAsync(host, horizon, id));
    }

    [Fact]
    public async Task The_refresh_token_is_replaced_at_each_refresh_and_the_access_token_kept_meanwhile()
    {
        await using var host = CanvaAccountTests.CanvaHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(owner, "Bienvenue");
        await ReadyAsync(owner);
        var fake = host.Service<Linkivi.Canva.FakeCanvaDesigns>();
        var before = await InCanvaAsync(host, horizon, db => db.Accounts.AsNoTracking().SingleAsync(Ct));

        await PageAsync(owner, $"/playlists/{id}?add=canva");
        await PageAsync(owner, $"/playlists/{id}?add=canva&q=Accueil");
        var after = await InCanvaAsync(host, horizon, db => db.Accounts.AsNoTracking().SingleAsync(Ct));

        Assert.Equal(1, fake.Refreshed);
        Assert.NotEqual(before.RefreshToken, after.RefreshToken);
        Assert.Null(after.LostAt);
    }

    [Fact]
    public async Task Another_company_never_sees_the_exports_nor_their_pages()
    {
        await using var host = CanvaAccountTests.CanvaHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var atlas = await OrganizationOfAsync(host, await host.VerifiedAccountAsync("lea@atlas.test", "Atlas"));
        var owner = await host.SignedInClientAsync(Owner);
        var lea = await host.SignedInClientAsync("lea@atlas.test");
        var id = await CreateAsync(owner, "Bienvenue");
        await ReadyAsync(owner);
        using var _ = await AddDesignAsync(owner, id, await VersionAsync(host, horizon, id), "fake-safety");
        var export = Assert.Single(await FinishedAsync(host, horizon));

        using var mine = await owner.GetAsync(new Uri($"/canva/exports/{export.Id}", UriKind.Relative), Ct);
        using var theirs = await lea.GetAsync(new Uri($"/canva/exports/{export.Id}", UriKind.Relative), Ct);
        using var page = await lea.GetAsync(new Uri($"/media/{export.Pages[0]}/thumbnail", UriKind.Relative), Ct);
        var seen = await InCanvaAsync(host, atlas, db => db.Exports.CountAsync(Ct));

        Assert.Equal(HttpStatusCode.OK, mine.StatusCode);
        Assert.Contains("\"done\"", await mine.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, theirs.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, page.StatusCode);
        Assert.Equal(0, seen);
    }
}
