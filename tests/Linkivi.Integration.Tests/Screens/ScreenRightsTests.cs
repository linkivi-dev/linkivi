using System.Net;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>Who sees and changes which screens (spec ecrans.md, « Droits » and « Cas limites »).</summary>
public class ScreenRightsTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Paul = "paul@atlas.test";

    [Fact]
    public async Task An_editor_limited_to_a_zone_sees_and_changes_only_the_screens_of_that_zone()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var siege = await AddZoneAsync(host, horizon, "Siège");
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Paul, "Atlas"), MemberRole.Editor, accueil);
        var owner = await host.SignedInClientAsync(Owner);
        var (playlist, _) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "Façade");
        var (hall, _) = await PairAsync(host, owner, "Hall", accueil);
        var (meeting, _) = await PairAsync(host, owner, "Salle de réunion", siege, playlist);
        var editor = await host.SignedInClientAsync(Paul);
        await SelectAsync(editor, horizon);

        var page = await PageAsync(editor, "/screens");
        var hidden = await PageAsync(editor, $"/screens?open={meeting}");
        var outside = await TextAsync(await ConnectAsync(editor, (await RequestCodeAsync(host)).Code, "Accueil 2", siege));
        var moved = await TextAsync(await SaveAsync(editor, hall, await ScreenVersionAsync(host, horizon, hall), "Hall", siege, null));
        var connected = await ConnectAsync(editor, (await RequestCodeAsync(host)).Code, "Accueil 2", accueil, playlist);
        var revision = (await PlaylistAsync(host, horizon, playlist)).PublishedRevision;
        await AddAsync(owner, playlist, await VersionAsync(host, horizon, playlist), await ImagesAsync(host, owner, horizon, "Hall"));
        var pending = await PageAsync(editor, "/screens");
        var publish = await TextAsync(await PublishScreensAsync(editor));

        Assert.Contains("Hall", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Salle de réunion", page, StringComparison.Ordinal);
        Assert.Contains("Cet écran n'existe plus.", hidden, StringComparison.Ordinal);
        Assert.Contains("Choisissez une de vos zones.", outside, StringComparison.Ordinal);
        Assert.Contains("Choisissez une de vos zones.", moved, StringComparison.Ordinal);
        Assert.StartsWith("/screens?done=Connected", connected.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
        Assert.Contains("publish-screens", pending, StringComparison.Ordinal);
        Assert.Contains("« Salle de réunion » diffuse aussi une liste à publier, et il est hors de vos zones : un administrateur doit publier.", publish, StringComparison.Ordinal);
        Assert.Equal(revision, (await PlaylistAsync(host, horizon, playlist)).PublishedRevision);
        var zones = await InScreensAsync(host, horizon, db => db.Screens.OrderBy(s => s.Name).Select(s => s.ZoneId).ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal([accueil, accueil, siege], zones);
    }

    [Fact]
    public async Task A_viewer_sees_the_screens_without_changing_them()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Paul, "Atlas"), MemberRole.Viewer);
        var owner = await host.SignedInClientAsync(Owner);
        var (screen, _) = await PairAsync(host, owner, "Accueil 1", zone);
        var viewer = await host.SignedInClientAsync(Paul);
        await SelectAsync(viewer, horizon);

        var page = await PageAsync(viewer, "/screens");
        var window = await PageAsync(viewer, $"/screens?open={screen}");
        var connect = await ConnectAsync(viewer, (await RequestCodeAsync(host)).Code, "Accueil 2", zone);
        var save = await SaveAsync(viewer, screen, await ScreenVersionAsync(host, horizon, screen), "Renommé", zone, null);
        var delete = await DeleteAsync(viewer, screen);
        var publish = await PublishScreensAsync(viewer);

        Assert.Contains("Accueil 1", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Connecter un écran", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Enregistrer", window, StringComparison.Ordinal);
        Assert.DoesNotContain("publish-screens", page, StringComparison.Ordinal);
        Assert.All(new[] { connect, save, delete, publish }, r => Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode));
        Assert.Equal(["Accueil 1"], await InScreensAsync(host, horizon, db => db.Screens.Select(s => s.Name).ToListAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task The_screens_of_a_deleted_zone_stand_in_the_default_zone_and_their_playlist_cannot_be_deleted()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var owner = await host.SignedInClientAsync(Owner);
        var (playlist, _) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "Façade");
        await PairAsync(host, owner, "Accueil 1", accueil, playlist);
        await InAsync(host, horizon, db => db.Zones.Where(z => z.Id == accueil).ExecuteDeleteAsync(TestContext.Current.CancellationToken));
        var defaultZone = await InAsync(host, horizon, db => db.Zones.SingleAsync(TestContext.Current.CancellationToken));

        var page = await PageAsync(owner, "/screens");
        var deletePlaylist = await PageAsync(owner, $"/playlists/{playlist}?delete=true");

        Assert.Contains($">{defaultZone.Name} <span class=\"muted\">1 écran</span>", page, StringComparison.Ordinal);
        Assert.Contains("Accueil 1", page, StringComparison.Ordinal);
        Assert.Contains("Choisissez d'abord une autre liste pour ces écrans : Accueil 1.", deletePlaylist, StringComparison.Ordinal);
    }
}
