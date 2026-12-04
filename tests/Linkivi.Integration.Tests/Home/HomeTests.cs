using Linkivi.Integration.Tests.Accounts;
using Linkivi.Media;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Home.HomeSteps;
using static Linkivi.Integration.Tests.Media.MediaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Home;

/// <summary>The home page of the back office (spec accueil.md, rules 1 to 14).</summary>
public class HomeTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task A_new_company_follows_three_steps_until_its_first_screen()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);

        var empty = Flat(await PageAsync(owner, "/"));
        var media = await ImagesAsync(host, owner, horizon, "Façade", "Hall");
        var imported = Flat(await PageAsync(owner, "/"));
        var importedMessage = Flat(await PageAsync(owner, "/media?done=Imported&n=2"));
        var playlist = await CreateAsync(owner, "Bienvenue");
        await AddAsync(owner, playlist, await VersionAsync(host, horizon, playlist), media);
        var created = Flat(await PageAsync(owner, "/"));
        var addedMessage = Flat(await PageAsync(owner, $"/playlists/{playlist}?done=Added"));
        await PairAsync(host, owner, "Hall du siège", (await ZonesAsync(host, horizon))[0], playlist);
        var connected = Flat(await PageAsync(owner, "/"));
        var laterMessage = Flat(await PageAsync(owner, "/media?done=Imported&n=2"));

        Assert.Contains("Pour commencer · 0 sur 3", empty, StringComparison.Ordinal);
        Assert.Contains("Votre premier écran en trois étapes", empty, StringComparison.Ordinal);
        Assert.Contains("En attente d’une liste", empty, StringComparison.Ordinal);
        Assert.Contains("/player</span>", empty, StringComparison.Ordinal);
        Assert.Contains("data-copy=", empty, StringComparison.Ordinal);
        Assert.DoesNotContain("Écrans en ligne", empty, StringComparison.Ordinal);
        Assert.DoesNotContain("apparaissent ici", empty, StringComparison.Ordinal);
        Assert.Contains("1 sur 3", imported, StringComparison.Ordinal);
        Assert.Contains("Plus que deux étapes", imported, StringComparison.Ordinal);
        Assert.Contains("2 médias importés", imported, StringComparison.Ordinal);
        Assert.Contains($"src=\"/media/{media[0]}/thumbnail\"", imported, StringComparison.Ordinal);
        Assert.Contains("Étape suivante : créer une liste", importedMessage, StringComparison.Ordinal);
        Assert.Contains("2 sur 3", created, StringComparison.Ordinal);
        Assert.Contains("Plus qu’une étape", created, StringComparison.Ordinal);
        Assert.Contains("Votre liste « Bienvenue » · 2 contenus", created, StringComparison.Ordinal);
        Assert.Contains($"href=\"/playlists/{playlist}\"", created, StringComparison.Ordinal);
        Assert.Contains("Étape suivante : connecter un écran", addedMessage, StringComparison.Ordinal);
        Assert.DoesNotContain("Pour commencer", connected, StringComparison.Ordinal);
        Assert.DoesNotContain("Étape suivante", laterMessage, StringComparison.Ordinal);
        Assert.Contains("Écrans en ligne", connected, StringComparison.Ordinal);
        Assert.Contains("Horizon SA · ", connected, StringComparison.Ordinal);
        Assert.Contains("Hall du siège n'a jamais été connecté", connected, StringComparison.Ordinal);
        Assert.Contains("href=\"/screens?connect=true\"", connected, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_figures_and_the_list_to_do_say_what_needs_the_person()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (playlist, images) = await PublishedPlaylistAsync(host, owner, horizon, "Accueil", "Offre de décembre", "Portes ouvertes");
        var (hall, hallToken) = await PairAsync(host, owner, "Hall du siège", zone, playlist);
        var (showroom, _) = await PairAsync(host, owner, "Showroom", zone, playlist);
        await HeartbeatAsync(Device(host, hallToken), (await StateAsync(Device(host, hallToken))).Revision);
        await SaveAsync(owner, showroom, await ScreenVersionAsync(host, horizon, showroom), "Showroom nord", zone, playlist);
        var today = await TodayAsync(host, horizon);
        await PeriodAsync(host, horizon, playlist, images[0], today.AddDays(2));
        await PeriodAsync(host, horizon, playlist, images[1], today.AddDays(-1));
        await InMediaAsync(host, horizon, async db =>
        {
            db.Items.Add(FailedVideo("Visite des locaux"));
            return await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        var home = Flat(await PageAsync(owner, "/"));

        Assert.Contains("1 sur 2", home, StringComparison.Ordinal);
        Assert.Contains("Showroom nord n'a jamais été connecté", home, StringComparison.Ordinal);
        Assert.Contains("1 écran attend « Publier »", home, StringComparison.Ordinal);
        Assert.Contains("value=\"publish-screens\"", home, StringComparison.Ordinal);
        Assert.Contains("Visite des locaux n'a pas pu être convertie", home, StringComparison.Ordinal);
        Assert.Contains("Offre de décembre s'arrête dans 2 jours", home, StringComparison.Ordinal);
        Assert.Contains("Portes ouvertes s'est arrêté hier", home, StringComparison.Ordinal);
        Assert.Contains($"href=\"/playlists/{playlist}\"", home, StringComparison.Ordinal);
        Assert.Contains("3 médias · 2 images, 1 vidéo</div>", home, StringComparison.Ordinal);
        Assert.Contains("data-stat=\"todo\">5<", home, StringComparison.Ordinal);
        Assert.True(home.IndexOf("aria-label=\"Showroom nord\"", StringComparison.Ordinal) < home.IndexOf("aria-label=\"Hall du siège\"", StringComparison.Ordinal), "The offline screen comes first.");
        Assert.DoesNotContain("Tout tourne", home, StringComparison.Ordinal);
        Assert.Equal(hall, (await InScreensAsync(host, horizon, db => db.Screens.SingleAsync(s => s.Name == "Hall du siège", TestContext.Current.CancellationToken))).Id);
    }

    [Fact]
    public async Task Publier_on_the_home_page_publishes_like_the_screens_page_and_then_all_is_running()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (playlist, _) = await PublishedPlaylistAsync(host, owner, horizon, "Accueil", "Façade");
        var (screen, token) = await PairAsync(host, owner, "Hall du siège", zone);
        await SaveAsync(owner, screen, await ScreenVersionAsync(host, horizon, screen), "Hall du siège", zone, playlist);

        var published = await PostFromAsync(owner, "/", "publish-screens", "/screens");
        await HeartbeatAsync(Device(host, token), (await StateAsync(Device(host, token))).Revision);
        var home = Flat(await PageAsync(owner, "/"));

        Assert.Equal("/screens?done=Published&count=1", published.Headers.Location?.PathAndQuery);
        Assert.Contains("Tout tourne", home, StringComparison.Ordinal);
        Assert.Contains("L'écran répond et montre la dernière version.", home, StringComparison.Ordinal);
        Assert.Contains("Les écrans montrent la dernière version", home, StringComparison.Ordinal);
        Assert.DoesNotContain("value=\"publish-screens\"", home, StringComparison.Ordinal);
        Assert.Contains("Claire Martin a publié l'écran « Hall du siège »", home, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_viewer_has_neither_shortcuts_nor_publier_and_an_editor_sees_only_the_screens_of_their_zones()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var siege = await AddZoneAsync(host, horizon, "Siège");
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync("paul@atlas.test", "Atlas"), MemberRole.Editor, accueil);
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync("lucas@atlas.test", "Atlas"), MemberRole.Viewer);
        var owner = await host.SignedInClientAsync(Owner);
        var (playlist, _) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "Façade");
        await PairAsync(host, owner, "Hall", accueil, playlist);
        var (meeting, _) = await PairAsync(host, owner, "Salle de réunion", siege, playlist);
        await SaveAsync(owner, meeting, await ScreenVersionAsync(host, horizon, meeting), "Salle du conseil", siege, playlist);

        var editor = Flat(await PageAsync(await host.SignedInClientAsync("paul@atlas.test"), "/"));
        var viewer = Flat(await PageAsync(await host.SignedInClientAsync("lucas@atlas.test"), "/"));
        var admin = Flat(await PageAsync(owner, "/"));

        Assert.Contains("Hall", editor, StringComparison.Ordinal);
        Assert.DoesNotContain("Salle", editor, StringComparison.Ordinal);
        Assert.Contains("a connecté l'écran « Hall »", editor, StringComparison.Ordinal);
        Assert.Contains("a importé « Façade »", editor, StringComparison.Ordinal);
        Assert.Contains("href=\"/media?import=true\"", editor, StringComparison.Ordinal);
        Assert.DoesNotContain("Tout le journal", editor, StringComparison.Ordinal);
        Assert.Contains("1 écran attend « Publier »", viewer, StringComparison.Ordinal);
        Assert.DoesNotContain("value=\"publish-screens\"", viewer, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/media?import=true\"", viewer, StringComparison.Ordinal);
        Assert.Contains("a connecté l'écran « Salle de réunion »", viewer, StringComparison.Ordinal);
        Assert.Contains("Tout le journal", admin, StringComparison.Ordinal);
        Assert.Contains("value=\"publish-screens\"", admin, StringComparison.Ordinal);
    }

    private static MediaItem FailedVideo(string name) => new()
    {
        Id = Guid.CreateVersion7(),
        Name = name,
        Kind = MediaKind.Video,
        State = MediaState.Failed,
        ContentType = "video/mp4",
        Extension = ".mp4",
        CreatedAt = DateTimeOffset.UtcNow,
    };
}
