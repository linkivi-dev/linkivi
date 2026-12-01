using System.Net;
using Linkivi.Integration.Tests.Accounts;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>What a screen shows and confirms (spec ecrans.md, rules 7, 11 to 13; players.md, rules 9 and 11).</summary>
public class ScreenPlaybackTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task A_chosen_playlist_waits_for_Publier_then_the_screen_is_updating_until_the_device_confirms_it()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (playlist, images) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "Façade", "Hall");
        var (screen, token) = await PairAsync(host, owner, "Accueil 1", zone);
        var device = Device(host, token);
        await HeartbeatAsync(device, (await StateAsync(device)).Revision);
        var online = await PageAsync(owner, "/screens");

        var saved = await SaveAsync(owner, screen, await ScreenVersionAsync(host, horizon, screen), "Accueil 1", zone, playlist);
        var pending = await PageAsync(owner, "/screens?done=SavedPending");
        var before = await StateAsync(device);
        var published = await PublishScreensAsync(owner);
        var done = await PageAsync(owner, "/screens?done=Published&count=1");
        var updating = await PageAsync(owner, "/screens");
        var state = await StateAsync(device);
        await HeartbeatAsync(device, state.Revision);
        var confirmed = await PageAsync(owner, "/screens");
        var window = await PageAsync(owner, $"/screens?open={screen}");

        Assert.Contains("En ligne", online, StringComparison.Ordinal);
        Assert.Contains("Navigateur web · player 1.0", online, StringComparison.Ordinal);
        Assert.Equal("/screens?done=SavedPending", saved.Headers.Location?.PathAndQuery);
        Assert.Contains("class=\"screen-pending\"", pending, StringComparison.Ordinal);
        Assert.Contains("name=\"_handler\" value=\"publish-screens\"", pending, StringComparison.Ordinal);
        Assert.Empty(before.Images);
        Assert.Equal("/screens?done=Published&count=1", published.Headers.Location?.PathAndQuery);
        Assert.Contains("Publié sur 1 écran.", done, StringComparison.Ordinal);
        Assert.DoesNotContain("publish-screens", done, StringComparison.Ordinal);
        Assert.Contains("Mise à jour", updating, StringComparison.Ordinal);
        Assert.Equal([$"/api/player/v1/media/{images[0]}", $"/api/player/v1/media/{images[1]}"], state.Images.Select(i => i.Url));
        Assert.All(state.Images, i => Assert.Equal(10, i.DurationSeconds));
        Assert.Contains("1 écran · 1 en ligne", confirmed, StringComparison.Ordinal);
        Assert.Contains("Bienvenue", confirmed, StringComparison.Ordinal);
        Assert.Contains($"src=\"/media/{images[0]}\"", window, StringComparison.Ordinal);
        Assert.Contains("Première image de « Bienvenue » (version publiée).", window, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_device_reads_the_images_of_its_playlist_and_nothing_else()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (playlist, images) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "Façade");
        var other = await ImagesAsync(host, owner, horizon, "Équipe");
        var (_, token) = await PairAsync(host, owner, "Accueil 1", zone, playlist);
        var device = Device(host, token);

        var shown = await device.GetAsync(new Uri($"/api/player/v1/media/{images[0]}", UriKind.Relative), TestContext.Current.CancellationToken);
        var notShown = await device.GetAsync(new Uri($"/api/player/v1/media/{other[0]}", UriKind.Relative), TestContext.Current.CancellationToken);
        var anonymous = await host.CreateClient().GetAsync(new Uri($"/api/player/v1/media/{images[0]}", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, shown.StatusCode);
        Assert.Equal("image/png", shown.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.NotFound, notShown.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    [Fact]
    public async Task Publier_and_deleting_reach_the_listening_device_at_once()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (playlist, images) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "Façade");
        var (screen, token) = await PairAsync(host, owner, "Accueil 1", zone, playlist);
        var device = Device(host, token);
        using var stream = await device.GetAsync(new Uri("/api/player/v1/events", UriKind.Relative), HttpCompletionOption.ResponseHeadersRead, TestContext.Current.CancellationToken);
        using var reader = new StreamReader(await stream.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken));
        var first = await EventAsync(reader);

        await ActAsync(owner, playlist, (await ItemsAsync(host, horizon, playlist))[0].Id, await VersionAsync(host, horizon, playlist), "remove");
        await AddAsync(owner, playlist, await VersionAsync(host, horizon, playlist), images[0], images[0]);
        var pendingPage = await PageAsync(owner, "/screens");
        await PublishScreensAsync(owner);
        var published = await EventAsync(reader);
        var expected = (await StateAsync(device)).Revision;
        await DeleteAsync(owner, screen);
        var end = await reader.ReadToEndAsync(TestContext.Current.CancellationToken);

        Assert.Equal("text/event-stream", stream.Content.Headers.ContentType?.MediaType);
        Assert.Contains("class=\"screen-pending\"", pendingPage, StringComparison.Ordinal);
        Assert.NotEqual(first, published);
        Assert.Equal(expected, published);
        Assert.DoesNotContain("event:", end, StringComparison.Ordinal);
    }

    /// <summary>The revision of the next « revision » event.</summary>
    private static async Task<string> EventAsync(StreamReader reader)
    {
        while (await reader.ReadLineAsync(TestContext.Current.CancellationToken) is { } line)
        {
            if (line.StartsWith("data: ", StringComparison.Ordinal))
            {
                return line["data: ".Length..];
            }
        }

        throw new InvalidOperationException("The event stream ended.");
    }
}
