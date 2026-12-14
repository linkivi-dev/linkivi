using Linkivi.Canva.Contracts;
using Linkivi.Playlists;
using static Linkivi.Integration.Tests.Canva.CanvaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Canva;

/// <summary>
/// « Image fixe » or « Animé » (applications.md, rule 99), with the fake Canva: a design chosen « Animé » is exported as one video and played
/// as a video; changing the choice in the window of the content exports it again, as a video or as images.
/// </summary>
public class CanvaAnimatedTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task A_design_chosen_animated_is_exported_as_one_video_that_the_screens_play()
    {
        await using var host = CanvaAccountTests.CanvaHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(owner, "Bienvenue");
        await ReadyAsync(owner);

        var window = await PageAsync(owner, $"/playlists/{id}?add=canva");
        var noMode = await TextAsync(await PostAsync(owner, $"/playlists/{id}?add=canva", "add-canva",
            ("Input.Version", await VersionAsync(host, horizon, id)), ("DesignId", "fake-week")));
        var nothingAdded = await ItemsAsync(host, horizon, id);
        using var _ = await AddDesignAsync(owner, id, await VersionAsync(host, horizon, id), "fake-week", mode: "animated");
        var export = Assert.Single(await FinishedAsync(host, horizon));
        var item = Assert.Single(await ItemsAsync(host, horizon, id));
        var settings = Applications.ReadCanva(item.Application, item.Settings)!;
        var (__, token) = await PairAsync(host, owner, "Accueil 1", zone, id);
        await PublishScreensAsync(owner);
        var shown = Assert.Single((await StateAsync(Device(host, token))).Images);
        var row = await PageAsync(owner, $"/playlists/{id}");

        Assert.Contains("Type de contenu", window, StringComparison.Ordinal);
        Assert.Contains("Une image par page, sans animation", window, StringComparison.Ordinal);
        Assert.Contains("Une vidéo avec les animations", window, StringComparison.Ordinal);
        Assert.DoesNotContain("checked", window.Substring(window.IndexOf("data-canva-modes", StringComparison.Ordinal), 1500), StringComparison.Ordinal);
        Assert.Contains("Choisissez le type de contenu : image fixe ou animé.", noMode, StringComparison.Ordinal);
        Assert.Empty(nothingAdded);
        Assert.Contains("data-canva-kind", row, StringComparison.Ordinal);
        Assert.Contains("badge-animated", row, StringComparison.Ordinal);
        Assert.Equal((CanvaExportState.Done, true, 1, 13), (export.State, export.IsVideo, export.Pages.Count, export.VideoSeconds));
        Assert.Equal((true, true, 13), (settings.IsVideo, settings.AnimatedShown, item.DurationSeconds));
        Assert.Equal((true, 13), (shown.Video, shown.DurationSeconds));
    }

    [Fact]
    public async Task Changing_the_choice_in_the_window_exports_the_design_again_as_a_video_then_as_images()
    {
        await using var host = CanvaAccountTests.CanvaHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(owner, "Bienvenue");
        await ReadyAsync(owner);
        using var _ = await AddDesignAsync(owner, id, await VersionAsync(host, horizon, id), "fake-welcome");
        await FinishedAsync(host, horizon);
        var content = Assert.Single(await ItemsAsync(host, horizon, id)).Id;

        var window = await PageAsync(owner, $"/playlists/{id}?content={content}");
        using var animated = await WindowAsync(owner, id, content, await VersionAsync(host, horizon, id), ("Mode", "animated"), ("Seconds", "0:10"));
        var asVideo = (await FinishedAsync(host, horizon))[^1];
        var video = Applications.ReadCanva(Applications.Canva, Assert.Single(await ItemsAsync(host, horizon, id)).Settings)!;
        using var still = await WindowAsync(owner, id, content, await VersionAsync(host, horizon, id), ("Mode", "still"), ("Plays", "1"));
        var exports = await FinishedAsync(host, horizon);
        var images = Applications.ReadCanva(Applications.Canva, Assert.Single(await ItemsAsync(host, horizon, id)).Settings)!;

        Assert.Contains("Type de contenu", window, StringComparison.Ordinal);
        Assert.Contains("le design est de nouveau exporté depuis Canva en vidéo", window, StringComparison.Ordinal);
        Assert.Equal($"/playlists/{id}?content={content}", animated.Headers.Location?.PathAndQuery);
        Assert.Equal((true, 1), (asVideo.IsVideo, asVideo.Pages.Count));
        Assert.Equal((true, true, 1, 13), (video.IsVideo, video.AnimatedShown, video.Pages.Count, video.TotalSeconds));
        Assert.Equal($"/playlists/{id}?content={content}", still.Headers.Location?.PathAndQuery);
        Assert.Equal(3, exports.Count);
        Assert.Equal((false, 6), (exports[^1].IsVideo, exports[^1].Pages.Count));
        Assert.Equal((false, false, 6, 60), (images.IsVideo, images.AnimatedShown, images.Pages.Count, images.TotalSeconds));
    }
}
