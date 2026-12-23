using System.Net;
using System.Net.Http.Json;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Screens.Player;
using Linkivi.Screens.Remote;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.RemoteSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>Restarting a player, forcing a publication and seeing the image of a screen (ecrans.md, rules 56 to 59).</summary>
public class RemoteOrderTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task A_restart_reaches_the_listening_device_which_does_it_once()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await ProAsync(host, Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        var (screen, token) = await PairAsync(host, owner, "Accueil 1", (await ZonesAsync(host, horizon))[0]);
        var device = Device(host, token);
        await AliveAsync(device);
        using var stream = await ListenAsync(device);

        await DoAsync(owner, RemoteAction.Restart, screen);
        var (id, action) = await OrderAsync(stream);
        var first = await ReceiveAsync(device, id);
        var second = await ReceiveAsync(device, id);

        Assert.Equal("restart", action);
        Assert.Equal((HttpStatusCode.NoContent, HttpStatusCode.NotFound), (first.StatusCode, second.StatusCode));
        Assert.Equal([CommandState.Received], (await CommandsAsync(host, horizon)).Select(c => c.State));
    }

    [Fact]
    public async Task A_device_that_comes_back_gets_the_order_of_the_last_minute_and_never_an_older_one()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await ProAsync(host, Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        var (screen, token) = await PairAsync(host, owner, "Accueil 1", (await ZonesAsync(host, horizon))[0]);
        var device = Device(host, token);
        await AliveAsync(device);
        await DoAsync(owner, RemoteAction.Restart, screen);
        await AgeAsync(host, horizon);
        var old = (await CommandsAsync(host, horizon))[0].Id;

        var late = await ReceiveAsync(device, old);
        await DoAsync(owner, RemoteAction.Restart, screen);
        using var stream = await ListenAsync(device);
        var (id, _) = await OrderAsync(stream);

        Assert.Equal(HttpStatusCode.NotFound, late.StatusCode);
        Assert.NotEqual(old, id);
    }

    [Fact]
    public async Task A_forced_publication_names_what_waits_then_publishes_and_has_every_file_taken_again()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await ProAsync(host, Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        var zone = (await ZonesAsync(host, horizon))[0];
        var (playlist, _) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "Façade");
        var (screen, token) = await PairAsync(host, owner, "Accueil 1", zone, playlist);
        await PairAsync(host, owner, "Salle de réunion", zone, playlist);
        var device = Device(host, token);
        await AliveAsync(device);
        using var stream = await ListenAsync(device);

        var upToDate = await DoAsync(owner, RemoteAction.Publish, screen);
        var (first, action) = await OrderAsync(stream);
        await ReceiveAsync(device, first);
        await ProgressAsync(device, first, 40);
        var sending = await PageAsync(owner, $"/screens?open={screen}&tab=remote");
        await ProgressAsync(device, first, 100);
        var sent = await PageAsync(owner, $"/screens?open={screen}&tab=remote");

        await AddAsync(owner, playlist, await VersionAsync(host, horizon, playlist), await ImagesAsync(host, owner, horizon, "Hall"));
        var before = await StateAsync(device);
        var asked = await TextAsync(await DoAsync(owner, RemoteAction.Publish, screen));
        var unchanged = await StateAsync(device);
        var confirmed = await DoAsync(owner, RemoteAction.Publish, screen, more: ("Confirmed", "true"));
        var after = await StateAsync(device);

        Assert.Contains("done=RemotePublish", upToDate.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
        Assert.Equal("refresh", action);
        Assert.Contains("Envoi à l’écran… 40 %", sending, StringComparison.Ordinal);
        Assert.Contains("data-moving=\"true\"", sending, StringComparison.Ordinal);
        Assert.Contains("À jour, publié à ", sent, StringComparison.Ordinal);
        Assert.DoesNotContain("data-moving", sent, StringComparison.Ordinal);
        Assert.Contains("Nouveaux contenus dans « Bienvenue »", asked, StringComparison.Ordinal);
        Assert.Contains("Un autre écran montre ces listes et les recevra aussi : « Salle de réunion ».", asked, StringComparison.Ordinal);
        Assert.Equal(before.Revision, unchanged.Revision);
        Assert.Contains("done=RemotePublish", confirmed.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
        Assert.NotEqual(before.Revision, after.Revision);
        Assert.Equal(2, after.Images.Count);
    }

    [Fact]
    public async Task One_click_gives_one_image_of_the_screen_and_a_refusal_says_why()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await ProAsync(host, Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        var (screen, token) = await PairAsync(host, owner, "Accueil 1", (await ZonesAsync(host, horizon))[0]);
        var device = Device(host, token);
        await AliveAsync(device);
        using var stream = await ListenAsync(device);

        var asking = ShotAsync(owner, screen);
        var (id, action) = await OrderAsync(stream);
        var fake = await device.PostAsync(Api($"captures/{id}"), new StringContent("<html>", System.Text.Encoding.UTF8, "image/jpeg"), TestContext.Current.CancellationToken);
        var big = await device.PostAsync(Api($"captures/{id}"), Jpeg(new byte[1024 * 1024]), TestContext.Current.CancellationToken);
        var given = await device.PostAsync(Api($"captures/{id}"), Jpeg(1, 2, 3), TestContext.Current.CancellationToken);
        var shot = await asking;
        var again = await device.PostAsync(Api($"captures/{id}"), Jpeg(4), TestContext.Current.CancellationToken);

        var second = ShotAsync(owner, screen);
        await device.PostAsJsonAsync(Api($"captures/{(await OrderAsync(stream)).Id}/failure"), new PlayerNoCapture("unsupported"), TestContext.Current.CancellationToken);
        var refused = await second;
        await AliveAsync(device, "web");
        var browser = await ShotAsync(owner, screen);

        Assert.Equal("capture", action);
        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.BadRequest), (fake.StatusCode, big.StatusCode));
        Assert.Equal((HttpStatusCode.NoContent, HttpStatusCode.NotFound), (given.StatusCode, again.StatusCode));
        Assert.Equal("image/jpeg", shot.Content.Headers.ContentType?.MediaType);
        Assert.Equal([0xFF, 0xD8, 0xFF, 1, 2, 3], await shot.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.Equal("no-store", shot.Headers.CacheControl?.ToString());
        Assert.Matches(@"^\d\d:\d\d:\d\d$", shot.Headers.GetValues("X-Taken-At").Single());
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Contains("trop ancienne", await JsonTextAsync(refused), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Conflict, browser.StatusCode);
    }

    private static async Task<string> JsonTextAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<Dictionary<string, string>>(TestContext.Current.CancellationToken))!["message"];
}
