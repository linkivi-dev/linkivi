using Linkivi.Integration.Tests.Accounts;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>« Retourner l'image » and the preview of the playlist in the window of a screen (spec ecrans.md, rules 9 bis and 16 bis; players.md, rule 16 bis).</summary>
public class ScreenMirrorTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task A_flipped_picture_reaches_the_device_once_published_and_both_flips_add_up()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (playlist, _) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "Façade");
        var (screen, token) = await PairAsync(host, owner, "Hall", zone, playlist);
        var device = Device(host, token);
        var plain = await StateAsync(device);

        var saved = await SaveAsync(owner, screen, await ScreenVersionAsync(host, horizon, screen), "Hall", zone, playlist,
            ("Input.Orientation", "Landscape"), ("Input.MirrorY", "true"));
        var waiting = await StateAsync(device);
        var cards = await PageAsync(owner, "/screens");
        await PublishScreensAsync(owner);
        var upsideDown = await StateAsync(device);
        var window = await PageAsync(owner, $"/screens?open={screen}");
        await SaveAsync(owner, screen, await ScreenVersionAsync(host, horizon, screen), "Hall", zone, playlist,
            ("Input.Orientation", "Landscape"), ("Input.MirrorX", "true"), ("Input.MirrorY", "true"));
        await PublishScreensAsync(owner);
        var halfTurn = await StateAsync(device);
        await SaveAsync(owner, screen, await ScreenVersionAsync(host, horizon, screen), "Hall", zone, playlist, ("Input.Orientation", "Landscape"));
        await PublishScreensAsync(owner);
        var back = await StateAsync(device);

        Assert.Equal((null, null), (plain.MirrorX, plain.MirrorY));
        Assert.Equal("/screens?done=SavedPending", saved.Headers.Location?.PathAndQuery);
        Assert.Equal((plain.Revision, null), (waiting.Revision, waiting.MirrorY));
        Assert.Contains("screen-pending", cards, StringComparison.Ordinal);
        Assert.Equal((null, true), (upsideDown.MirrorX, upsideDown.MirrorY));
        Assert.NotEqual(plain.Revision, upsideDown.Revision);
        Assert.Contains("name=\"Input.MirrorY\" value=\"true\" checked", window, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Input.MirrorX\" value=\"true\" checked", window, StringComparison.Ordinal);
        Assert.Equal((true, true), (halfTurn.MirrorX, halfTurn.MirrorY));
        Assert.NotEqual(upsideDown.Revision, halfTurn.Revision);
        Assert.Equal((null, null, plain.Revision), (back.MirrorX, back.MirrorY, back.Revision));
    }

    [Fact]
    public async Task The_window_plays_the_contents_of_the_playlist_even_before_it_is_published()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var media = await ImagesAsync(host, owner, horizon, "Façade", "Hall");
        var playlist = await CreateAsync(owner, "Nouvelle liste");
        await AddAsync(owner, playlist, await VersionAsync(host, horizon, playlist), media);
        var (screen, _) = await PairAsync(host, owner, "Hall", zone, playlist);
        var (empty, _) = await PairAsync(host, owner, "Accueil", zone);

        var window = await PageAsync(owner, $"/screens?open={screen}");
        var neutral = await PageAsync(owner, $"/screens?open={empty}");

        Assert.Contains("data-screen-slides", window, StringComparison.Ordinal);
        Assert.Contains($"src=\"/media/{media[0]}\"", window, StringComparison.Ordinal);
        Assert.Contains($"src=\"/media/{media[1]}\"", window, StringComparison.Ordinal);
        Assert.DoesNotContain("data-screen-slides", neutral, StringComparison.Ordinal);
        Assert.Contains("screen-preview-neutral", neutral, StringComparison.Ordinal);
    }
}
