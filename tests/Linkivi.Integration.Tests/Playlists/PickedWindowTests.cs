using Linkivi.Canva;
using Linkivi.Google;
using Linkivi.Immich;
using Linkivi.Media.Contracts;
using Linkivi.Playlists;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Media.MediaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PickedSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>
/// What someone does while the files of a source are copied, or once a copy failed (applications.md, rules 133 to 136): a window stays valid, a
/// refused copy is tried again, too many files are refused.
/// </summary>
public class PickedWindowTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_slideshow_window_opened_before_the_copies_arrive_still_saves_its_settings()
    {
        await using var host = SourcesHost(await postgres.CreateDatabaseAsync());
        var (client, horizon, id) = await ReadyAsync(host);
        host.Service<FakeImmichServer>().Holds = true;
        using var added = await PickAsync(client, id, "slideshow-images", Photo(0), Photo(1));
        var item = Assert.Single(await ItemsAsync(host, horizon, id));
        var opened = await VersionAsync(host, horizon, id);
        var waiting = await SlidesAsync(host, horizon, id);

        host.Service<FakeImmichServer>().Holds = false;
        var files = await SettledAsync(host, horizon);
        using var saved = await SettingsAsync(client, id, item.Id, opened,
            ("Seconds", "10"), ("Media", $"{waiting[1]}"), ("Media", $"{waiting[0]}"), ($"Own.{waiting[1]}", "seconds"), ($"Seconds.{waiting[1]}", "25"));
        var after = Assert.Single(await ItemsAsync(host, horizon, id));
        using var late = await SettingsAsync(client, id, item.Id, opened, ("Seconds", "12"), ("Media", $"{waiting[0]}"));
        var kept = Assert.Single(await ItemsAsync(host, horizon, id));

        var slides = Applications.ReadSlideshow(after.Application, after.Settings)!.Media;
        Assert.EndsWith("?done=Saved", saved.Headers.Location!.OriginalString, StringComparison.Ordinal);
        Assert.Equal(waiting.Reverse().Select(w => files.Single(f => f.Id == w).MediaId!.Value), slides.Select(s => s.MediaId));
        Assert.Equal(25, slides[0].Duration);
        Assert.Equal(35, after.DurationSeconds);
        Assert.Null(late.Headers.Location);
        Assert.Equal(after.Settings, kept.Settings);
    }

    [Fact]
    public async Task A_video_window_opened_before_the_copy_arrives_saves_and_keeps_the_whole_video()
    {
        await using var host = SourcesHost(await postgres.CreateDatabaseAsync());
        var (client, horizon, id) = await ReadyAsync(host);
        host.Service<FakeImmichServer>().Holds = true;
        using var single = await PickAsync(client, id, "video", ImmichVideo);
        using var many = await PickAsync(client, id, "slideshow-videos", ImmichVideo);
        var items = await ItemsAsync(host, horizon, id);
        var opened = await VersionAsync(host, horizon, id);

        host.Service<FakeImmichServer>().Holds = false;
        var file = Assert.Single(await SettledAsync(host, horizon));
        var length = (await ItemsAsync(host, horizon, id))[0].DurationSeconds;
        using var saved = await SettingsAsync(client, id, items[0].Id, opened, ("Plays", "2"));
        using var slides = await SettingsAsync(client, id, items[1].Id, await VersionAsync(host, horizon, id), ("Media", $"{file.Id}"), ($"Plays.{file.Id}", "3"));
        var after = await ItemsAsync(host, horizon, id);

        Assert.True(length > 0);
        Assert.EndsWith("?done=Saved", saved.Headers.Location!.OriginalString, StringComparison.Ordinal);
        Assert.EndsWith("?done=Saved", slides.Headers.Location!.OriginalString, StringComparison.Ordinal);
        Assert.Equal(2 * length, after[0].DurationSeconds);
        Assert.Equal(3 * length, after[1].DurationSeconds);
        Assert.Equal(file.MediaId, MediaOf(after[0]));
    }

    [Fact]
    public async Task A_window_opened_before_someone_else_changed_the_list_is_still_refused()
    {
        await using var host = SourcesHost(await postgres.CreateDatabaseAsync());
        var (client, horizon, id) = await ReadyAsync(host);
        host.Service<FakeImmichServer>().Holds = true;
        using var added = await PickAsync(client, id, "image", Photo(0));
        var item = Assert.Single(await ItemsAsync(host, horizon, id));
        var opened = await VersionAsync(host, horizon, id);
        using var other = await SettingsAsync(client, id, item.Id, opened, ("Duration", "20"));
        host.Service<FakeImmichServer>().Holds = false;
        await SettledAsync(host, horizon);

        using var late = await SettingsAsync(client, id, item.Id, opened, ("Duration", "30"));

        Assert.Null(late.Headers.Location);
        Assert.Equal(20, Assert.Single(await ItemsAsync(host, horizon, id)).DurationSeconds);
    }

    [Fact]
    public async Task An_update_refused_by_Canva_is_copied_once_retried()
    {
        await using var host = SourcesHost(await postgres.CreateDatabaseAsync());
        var (client, horizon, id) = await ReadyAsync(host);
        using var added = await PickAsync(client, id, "image", "canva:fake-week");
        await SettledAsync(host, horizon);
        var item = Assert.Single(await ItemsAsync(host, horizon, id));
        var canva = host.Service<FakeCanvaDesigns>();

        canva.RefusesExports = true;
        canva.Change("fake-week", FakeCanvaCatalog.Changed.AddDays(3));
        await FollowCanvaAsync(host, horizon);
        var refused = (await SettledAsync(host, horizon)).Single(f => f.Page == 1);
        canva.RefusesExports = false;
        using var retried = await PostAsync(client, $"/playlists/{id}?content={item.Id}", "content-settings",
            ("Input.Version", await VersionAsync(host, horizon, id)), ("Duration", "10"), ("act", $"retry:{refused.Id}"));
        var copied = (await SettledAsync(host, horizon)).Single(f => f.Page == 1);

        Assert.Equal(LibraryCopyProblem.Refused, refused.Problem);
        Assert.Equal(MediaOf(item), refused.MediaId);
        Assert.Equal(LibraryCopyProblem.None, copied.Problem);
        Assert.NotEqual(refused.MediaId, copied.MediaId);
        Assert.Equal(copied.MediaId, MediaOf(Assert.Single(await ItemsAsync(host, horizon, id))));
    }

    [Fact]
    public async Task Retrying_once_the_source_is_uninstalled_says_so()
    {
        await using var host = SourcesHost(await postgres.CreateDatabaseAsync());
        var (client, horizon, id) = await ReadyAsync(host);
        host.Service<FakeGoogleFiles>().Drive.Refused["drive-front"] = true;
        using var added = await PickAsync(client, id, "image", "google-drive:drive-front");
        await SettledAsync(host, horizon);
        var item = Assert.Single(await ItemsAsync(host, horizon, id));
        using var removed = await PostAsync(client, "/settings/apps?uninstall=google-drive", "uninstall-app", ("app", "google-drive"));

        using var retried = await ActAsync(client, id, item.Id, await VersionAsync(host, horizon, id), "retry");
        var answer = System.Net.WebUtility.HtmlDecode(await retried.Content.ReadAsStringAsync(Ct));

        Assert.True(retried.IsSuccessStatusCode);
        Assert.Contains("Google Drive n’est plus installé.", answer, StringComparison.Ordinal);
        Assert.False(Assert.Single(await FilesAsync(host, horizon)).Running);
    }

    [Fact]
    public async Task More_than_a_hundred_images_are_refused_pages_included()
    {
        await using var host = SourcesHost(await postgres.CreateDatabaseAsync());
        var (client, horizon, id) = await ReadyAsync(host);

        using var refused = await PickAsync(client, id, "slideshow-images", [.. Enumerable.Range(0, 97).Select(_ => $"{Guid.NewGuid()}"), "canva:fake-week"]);
        var answer = System.Net.WebUtility.HtmlDecode(await refused.Content.ReadAsStringAsync(Ct));

        Assert.Contains("100 images ou vidéos au maximum", answer, StringComparison.Ordinal);
        Assert.Empty(await ItemsAsync(host, horizon, id));
        Assert.Empty(await FilesAsync(host, horizon));
    }

    [Fact]
    public async Task A_page_taken_out_of_a_design_then_put_back_joins_the_slideshow_again()
    {
        await using var host = SourcesHost(await postgres.CreateDatabaseAsync());
        var (client, horizon, id) = await ReadyAsync(host);
        using var added = await PickAsync(client, id, "slideshow-images", "canva:fake-safety");
        await SettledAsync(host, horizon);

        host.Service<FakeCanvaDesigns>().Resize("fake-safety", 2, FakeCanvaCatalog.Changed.AddDays(3));
        await FollowCanvaAsync(host, horizon);
        await SettledAsync(host, horizon);
        var shorter = await SlidesAsync(host, horizon, id);
        host.Service<FakeCanvaDesigns>().Resize("fake-safety", 3, FakeCanvaCatalog.Changed.AddDays(4));
        await FollowCanvaAsync(host, horizon);
        var files = await SettledAsync(host, horizon);
        var again = await SlidesAsync(host, horizon, id);

        Assert.Equal(2, shorter.Count);
        Assert.Equal(files.OrderBy(f => f.Page).Select(f => f.MediaId!.Value), again);
        Assert.All(files, f => Assert.Equal(LibraryCopyProblem.None, f.Problem));
    }

    [Fact]
    public async Task Deleting_a_list_frees_the_copies_only_it_showed()
    {
        await using var host = SourcesHost(await postgres.CreateDatabaseAsync());
        var (client, horizon, id) = await ReadyAsync(host);
        using var added = await PickAsync(client, id, "image", Photo(0));
        await SettledAsync(host, horizon);
        await InMediaAsync(host, horizon, db => db.Items.ExecuteUpdateAsync(s => s.SetProperty(i => i.CreatedAt, i => i.CreatedAt.AddHours(-1)), Ct));

        using var deleted = await PostAsync(client, $"/playlists/{id}?delete=true", "delete-playlist");

        Assert.EndsWith("done=Deleted", deleted.Headers.Location!.OriginalString, StringComparison.Ordinal);
        Assert.Equal(0, await InMediaAsync(host, horizon, db => db.Items.CountAsync(i => i.Attached, Ct)));
    }

    [Fact]
    public async Task Changing_the_image_of_a_design_reopens_on_its_page()
    {
        await using var host = SourcesHost(await postgres.CreateDatabaseAsync());
        var (client, horizon, id) = await ReadyAsync(host);
        using var added = await PickAsync(client, id, "image", "canva:fake-week", "page=3");
        await SettledAsync(host, horizon);
        var item = Assert.Single(await ItemsAsync(host, horizon, id));

        var window = await PageAsync(client, $"/playlists/{id}?content={item.Id}&change=true");

        Assert.Contains("data-page=\"3\"", window, StringComparison.Ordinal);
    }
}
