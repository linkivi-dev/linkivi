using System.Net;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations.Contracts;
using Linkivi.Screens.Remote;
using static Linkivi.Integration.Tests.Organizations.OfferLimitSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.RemoteSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>Who drives which screens from a distance, and in which offer (ecrans.md, rules 60 and 61).</summary>
public class RemoteRightsTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Paul = "paul@atlas.test";

    [Fact]
    public async Task Another_organization_drives_nothing_and_sees_no_image()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await ProAsync(host, Owner, "Horizon SA");
        var atlas = await ProAsync(host, Paul, "Atlas");
        var claire = await host.SignedInClientAsync(Owner);
        var paul = await host.SignedInClientAsync(Paul);
        var zone = (await ZonesAsync(host, horizon))[0];
        var (screen, token) = await PairAsync(host, claire, "Accueil 1", zone);
        var (_, other) = await PairAsync(host, paul, "Atlas 1", (await ZonesAsync(host, atlas))[0]);
        await AliveAsync(Device(host, token));
        await DoAsync(claire, RemoteAction.Restart, screen);
        var command = (await CommandsAsync(host, horizon))[0].Id;

        foreach (var action in Enum.GetValues<RemoteAction>().Where(a => a != RemoteAction.Update))
        {
            Assert.Contains("Cet écran n'existe plus.", await TextAsync(await DoAsync(paul, action, screen)), StringComparison.Ordinal);
            Assert.Null((await DoAsync(paul, action, zone, zone: true)).Headers.Location);
        }

        // The updates are asked in their own tab only.
        Assert.Null((await DoAsync(claire, RemoteAction.Update, screen)).Headers.Location);
        Assert.Equal(HttpStatusCode.Conflict, (await ShotAsync(paul, screen)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ReceiveAsync(Device(host, other), command)).StatusCode);
        Assert.Empty(await CommandsAsync(host, atlas));
        Assert.Equal([RemoteAction.Restart], (await CommandsAsync(host, horizon)).Select(c => c.Action));
    }

    [Fact]
    public async Task An_editor_drives_the_screens_of_their_zones_and_a_viewer_only_asks_for_an_image()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await ProAsync(host, Owner, "Horizon SA");
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var siege = await AddZoneAsync(host, horizon, "Siège");
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Paul, "Atlas"), MemberRole.Editor, accueil);
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync("lea@atlas.test", "Atlas"), MemberRole.Viewer);
        var owner = await host.SignedInClientAsync(Owner);
        var (hall, token) = await PairAsync(host, owner, "Hall", accueil);
        var (meeting, second) = await PairAsync(host, owner, "Salle de réunion", siege);
        await AliveAsync(Device(host, token));
        await AliveAsync(Device(host, second));
        var editor = await host.SignedInClientAsync(Paul);
        var viewer = await host.SignedInClientAsync("lea@atlas.test");

        var own = await DoAsync(editor, RemoteAction.Restart, hall);
        var outside = await TextAsync(await DoAsync(editor, RemoteAction.Restart, meeting));
        var looked = await PageAsync(viewer, "/screens");
        var asked = await DoAsync(viewer, RemoteAction.Restart, hall);

        Assert.Contains("done=RemoteRestart", own.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
        Assert.Contains("Cet écran n'existe plus.", outside, StringComparison.Ordinal);
        Assert.Contains($"/screens?open={hall}&tab=remote&see=true", looked, StringComparison.Ordinal);
        Assert.DoesNotContain("Redémarrer", looked, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, asked.StatusCode);
        Assert.Single(await CommandsAsync(host, horizon));
    }

    [Fact]
    public async Task An_editor_cannot_force_a_playlist_that_a_screen_outside_their_zones_shows_too()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await ProAsync(host, Owner, "Horizon SA");
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var siege = await AddZoneAsync(host, horizon, "Siège");
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Paul, "Atlas"), MemberRole.Editor, accueil);
        var owner = await host.SignedInClientAsync(Owner);
        var (playlist, _) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "Façade");
        var (hall, token) = await PairAsync(host, owner, "Hall", accueil, playlist);
        await PairAsync(host, owner, "Salle de réunion", siege, playlist);
        await AliveAsync(Device(host, token));
        await AddAsync(owner, playlist, await VersionAsync(host, horizon, playlist), await ImagesAsync(host, owner, horizon, "Neige"));
        var editor = await host.SignedInClientAsync(Paul);

        var refused = await TextAsync(await DoAsync(editor, RemoteAction.Publish, hall, more: ("Confirmed", "true")));

        Assert.Contains("« Salle de réunion » diffuse aussi une liste à publier", refused, StringComparison.Ordinal);
        Assert.Empty(await CommandsAsync(host, horizon));
    }

    [Fact]
    public async Task Essential_shows_the_tab_locked_and_refuses_everything_but_waking()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await ProAsync(host, Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        var (screen, token) = await PairAsync(host, owner, "Accueil 1", (await ZonesAsync(host, horizon))[0]);
        var device = Device(host, token);
        await AliveAsync(device);
        await DoAsync(owner, RemoteAction.Sleep, screen);
        await StateAsync(device);
        await OnPlanAsync(host, horizon, Plan.Essential);

        var page = await PageAsync(owner, "/screens");
        var tab = await PageAsync(owner, $"/screens?open={screen}&tab=remote");
        var restart = await TextAsync(await DoAsync(owner, RemoteAction.Restart, screen));
        var shot = await ShotAsync(owner, screen);
        var woken = await DoAsync(owner, RemoteAction.Wake, screen);
        await OnPlanAsync(host, horizon, Plan.Pro);
        var pro = await PageAsync(owner, $"/screens?open={screen}&tab=remote");

        Assert.DoesNotContain("screen-more", page, StringComparison.Ordinal);
        Assert.Contains("Le pilotage à distance est réservé à Pro", tab, StringComparison.Ordinal);
        Assert.Contains("Passer à Pro", tab, StringComparison.Ordinal);
        Assert.DoesNotContain("Redémarrer", tab, StringComparison.Ordinal);
        Assert.Contains("Le pilotage à distance est réservé à Pro.", restart, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Conflict, shot.StatusCode);
        Assert.Contains("done=RemoteWake", woken.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
        Assert.Contains("Redémarrer", pro, StringComparison.Ordinal);
    }
}
