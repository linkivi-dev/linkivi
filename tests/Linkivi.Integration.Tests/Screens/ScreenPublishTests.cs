using System.Net;
using System.Text.Json;
using Linkivi.Integration.Tests.Accounts;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>« Publier » of the Screens page and its state read while the page is open (spec ecrans.md, rules 8, 17 and 18).</summary>
public class ScreenPublishTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task Publier_sends_every_waiting_screen_and_the_changed_playlists_at_once()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var siege = await AddZoneAsync(host, horizon, "Siège");
        var owner = await host.SignedInClientAsync(Owner);
        var empty = await CreateAsync(owner, "Nouveautés");
        var (hall, hallToken) = await PairAsync(host, owner, "Hall", accueil, empty);
        var (playlist, _) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "Façade");
        var (meeting, meetingToken) = await PairAsync(host, owner, "Salle de réunion", accueil, playlist);
        var calm = await PageAsync(owner, "/screens");
        var nothing = await PublishScreensAsync(owner);

        await SaveAsync(owner, meeting, await ScreenVersionAsync(host, horizon, meeting), "Salle de réunion", siege, playlist);
        var zoneOnly = await PageAsync(owner, "/screens");
        await AddAsync(owner, playlist, await VersionAsync(host, horizon, playlist), await ImagesAsync(host, owner, horizon, "Hall"));
        await SaveAsync(owner, hall, await ScreenVersionAsync(host, horizon, hall), "Hall 2", accueil, empty);
        var waiting = await PageAsync(owner, "/screens");
        var media = await PageAsync(owner, "/media");
        var before = await StateAsync(Device(host, meetingToken));
        var published = await PublishScreensAsync(owner);
        var after = await PageAsync(owner, "/screens");

        Assert.Empty((await StateAsync(Device(host, hallToken))).Images);
        Assert.DoesNotContain("publish-screens", calm, StringComparison.Ordinal);
        Assert.DoesNotContain("nav-mark", calm, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, nothing.StatusCode);
        Assert.DoesNotContain("publish-screens", zoneOnly, StringComparison.Ordinal);
        Assert.Contains("publish-screens", waiting, StringComparison.Ordinal);
        Assert.Equal(2, CountOf("class=\"screen-pending\"", waiting));
        Assert.True(waiting.IndexOf("publish-screens", StringComparison.Ordinal) < waiting.IndexOf("Connecter un écran", StringComparison.Ordinal));
        Assert.Contains("nav-mark", media, StringComparison.Ordinal);
        Assert.Single(before.Images);
        Assert.Equal("/screens?done=Published&count=2", published.Headers.Location?.PathAndQuery);
        Assert.Equal(2, (await StateAsync(Device(host, meetingToken))).Images.Count);
        Assert.Equal("Hall 2", (await StateAsync(Device(host, hallToken))).Name);
        Assert.DoesNotContain("class=\"screen-pending\"", after, StringComparison.Ordinal);
        Assert.DoesNotContain("nav-mark", after, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_open_page_reads_the_state_of_the_screens_it_may_see()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (screen, token) = await PairAsync(host, owner, "Accueil 1", zone);
        await PairAsync(host, owner, "Accueil 2", zone);
        var device = Device(host, token);
        await HeartbeatAsync(device, (await StateAsync(device)).Revision);

        var live = JsonDocument.Parse(await owner.GetStringAsync(new Uri("/screens/live", UriKind.Relative), TestContext.Current.CancellationToken)).RootElement;
        var anonymous = await host.CreateClient().GetAsync(new Uri("/screens/live", UriKind.Relative), TestContext.Current.CancellationToken);
        var online = live.GetProperty("screens").EnumerateArray().Single(s => s.GetProperty("id").GetGuid() == screen);

        Assert.Equal("2 écrans · 1 en ligne · 1 hors ligne", live.GetProperty("summary").GetString());
        Assert.Equal(2, live.GetProperty("screens").GetArrayLength());
        Assert.False(online.GetProperty("offline").GetBoolean());
        Assert.Equal("En ligne", online.GetProperty("state").GetString());
        Assert.Contains("Navigateur web · player 1.0", online.GetProperty("contact").GetString(), StringComparison.Ordinal);
        Assert.NotEqual(HttpStatusCode.OK, anonymous.StatusCode);
    }

    private static int CountOf(string text, string page) => (page.Length - page.Replace(text, "", StringComparison.Ordinal).Length) / text.Length;
}
