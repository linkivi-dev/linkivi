using Linkivi.Canva;
using Linkivi.Google;
using Linkivi.Immich;
using Linkivi.Integration.Tests.Google;
using Linkivi.Organizations.Billing;
using Linkivi.Organizations.Contracts;
using Linkivi.Playlists;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Media.MediaSteps;
using static Linkivi.Integration.Tests.Organizations.OfferLimitSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PickedSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>
/// The images and videos of Immich, Google Drive and Canva in Image, Vidéo and the Diaporamas (applications.md, rules 131 to 137; ADR 0048): each
/// is copied once in the background, takes its place in every list that shows it, and is followed.
/// </summary>
public class PickedFilesTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_image_of_each_source_waits_off_the_screens_then_plays_from_its_copy()
    {
        await using var host = SourcesHost(await postgres.CreateDatabaseAsync());
        var (client, horizon, id) = await ReadyAsync(host);
        host.Service<FakeImmichServer>().Holds = true;

        using var photo = await PickAsync(client, id, "image", Photo(0));
        using var drive = await PickAsync(client, id, "image", "google-drive:drive-front");
        using var canva = await PickAsync(client, id, "image", "canva:fake-week", "page=2");
        var waiting = await PageAsync(client, $"/playlists/{id}");
        var immich = (await FilesAsync(host, horizon)).Single(f => f.Source == "immich");
        var progress = await client.GetStringAsync(new Uri($"/playlists/picked/{immich.Id}", UriKind.Relative), Ct);
        var held = await DraftAsync(host, horizon, id);
        host.Service<FakeImmichServer>().Holds = false;
        var files = await SettledAsync(host, horizon);
        var draft = await DraftAsync(host, horizon, id);
        var items = await ItemsAsync(host, horizon, id);
        var page = await PageAsync(client, $"/playlists/{id}");

        Assert.EndsWith("?done=Copying", photo.Headers.Location!.OriginalString, StringComparison.Ordinal);
        Assert.Contains($"data-picked=\"{immich.Id}\"", waiting, StringComparison.Ordinal);
        Assert.Contains("data-source-badge=\"immich\"", waiting, StringComparison.Ordinal);
        Assert.DoesNotContain($"/media/{immich.Id}", waiting, StringComparison.Ordinal);
        Assert.Contains("\"done\":false", progress, StringComparison.Ordinal);
        Assert.DoesNotContain(held, c => c.MediaId == immich.Id);
        Assert.Equal(3, draft.Count);
        Assert.All(files, f => Assert.True(f.MediaId is not null && f.CopiedAt is not null));
        Assert.Equal(4, files.Count(f => f.Source == "canva"));
        Assert.Subset(files.Select(f => f.MediaId!.Value).ToHashSet(), items.Select(MediaOf).ToHashSet());
        Assert.Equal(2, files.Single(f => f.MediaId == MediaOf(items[2])).Page);
        Assert.DoesNotContain("data-picked=", page, StringComparison.Ordinal);
        Assert.Contains("Accueil — semaine 50 · 2", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_videos_of_the_three_sources_play_for_their_length_once_converted()
    {
        await using var host = SourcesHost(await postgres.CreateDatabaseAsync());
        var (client, horizon, id) = await ReadyAsync(host);

        using var added = await PickAsync(client, id, "slideshow-videos", ImmichVideo, "google-drive:drive-visit", "canva:fake-welcome");
        using var single = await PickAsync(client, id, "video", ImmichVideo);
        var before = await ItemsAsync(host, horizon, id);
        var window = await PageAsync(client, $"/playlists/{id}?content={before[1].Id}");
        using var saved = await SettingsAsync(client, id, before[1].Id, await VersionAsync(host, horizon, id), ("Plays", "2"));
        var files = await SettledAsync(host, horizon);
        var after = await ItemsAsync(host, horizon, id);
        var slides = Applications.ReadSlideshow(after[0].Application, after[0].Settings)!;
        var draft = await DraftAsync(host, horizon, id);

        Assert.Equal(3, files.Count);
        Assert.Contains("data-extract-later", window, StringComparison.Ordinal);
        Assert.Equal(0, before[1].DurationSeconds);
        Assert.Equal(3, slides.Media.Count);
        Assert.All(slides.Media, m => Assert.True(m.Seconds > 0));
        Assert.Equal(slides.TotalSeconds(after[0].Application), after[0].DurationSeconds);
        Assert.Equal(2 * slides.Media[0].Seconds, after[1].DurationSeconds);
        Assert.Equal(4, draft.Count);
        Assert.All(draft, c => Assert.Equal(PublishedContent.Video, c.Application));
    }

    [Fact]
    public async Task A_file_shown_by_two_lists_is_copied_once_and_leaves_the_storage_with_the_last_one()
    {
        await using var host = SourcesHost(await postgres.CreateDatabaseAsync());
        var (client, horizon, first) = await ReadyAsync(host);
        var second = await CreateAsync(client, "Siège");

        using var a = await PickAsync(client, first, "image", Photo(0));
        using var b = await PickAsync(client, second, "image", Photo(0));
        await SettledAsync(host, horizon);
        var one = Assert.Single(await ItemsAsync(host, horizon, first));
        var two = Assert.Single(await ItemsAsync(host, horizon, second));
        await AgeAsync(host, horizon);
        using var c = await ActAsync(client, first, one.Id, await VersionAsync(host, horizon, first), "remove");
        var kept = await CopiesAsync(host, horizon);
        using var d = await ActAsync(client, second, two.Id, await VersionAsync(host, horizon, second), "remove");
        var left = await CopiesAsync(host, horizon);

        Assert.Equal(MediaOf(one), MediaOf(two));
        Assert.Equal(1, kept);
        Assert.Equal(0, left);
    }

    [Fact]
    public async Task A_canva_design_gives_its_pages_to_a_slideshow_and_follows_the_pages_added_and_taken_out()
    {
        await using var host = SourcesHost(await postgres.CreateDatabaseAsync());
        var (client, horizon, id) = await ReadyAsync(host);
        using var added = await PickAsync(client, id, "slideshow-images", "canva:fake-safety", "google-drive:drive-hall");
        await SettledAsync(host, horizon);
        var first = await SlidesAsync(host, horizon, id);
        await PublishAsync(host, horizon, id);

        host.Service<FakeCanvaDesigns>().Resize("fake-safety", 5, FakeCanvaCatalog.Changed.AddDays(3));
        await FollowCanvaAsync(host, horizon);
        await SettledAsync(host, horizon);
        var longer = await SlidesAsync(host, horizon, id);
        var playlist = await PlaylistAsync(host, horizon, id);
        host.Service<FakeCanvaDesigns>().Resize("fake-safety", 2, FakeCanvaCatalog.Changed.AddDays(4));
        await FollowCanvaAsync(host, horizon);
        var files = await SettledAsync(host, horizon);
        var shorter = await SlidesAsync(host, horizon, id);

        Assert.Equal(4, first.Count);
        Assert.Equal(6, longer.Count);
        Assert.Contains(first[3], longer);
        Assert.Empty(first.Take(3).Intersect(longer));
        Assert.NotEqual(playlist.PublishedRevision, playlist.DraftRevision);
        Assert.Equal(3, shorter.Count);
        Assert.Contains(files.Single(f => f is { Source: "canva", Page: 2 }).MediaId!.Value, shorter);
    }

    [Fact]
    public async Task The_window_of_an_image_changes_the_page_of_its_design_and_keeps_its_settings()
    {
        await using var host = SourcesHost(await postgres.CreateDatabaseAsync());
        var (client, horizon, id) = await ReadyAsync(host);
        using var added = await PickAsync(client, id, "image", "canva:fake-week");
        await SettledAsync(host, horizon);
        var item = Assert.Single(await ItemsAsync(host, horizon, id));

        var window = await PageAsync(client, $"/playlists/{id}?content={item.Id}");
        using var next = await PostAsync(client, $"/playlists/{id}?content={item.Id}", "content-settings",
            ("Input.Version", await VersionAsync(host, horizon, id)), ("act", "page:3"), ("Duration", "25"), ("Fit", "fill"));
        var files = await SettledAsync(host, horizon);
        var after = Assert.Single(await ItemsAsync(host, horizon, id));

        Assert.Contains("Page 1 sur 4", window, StringComparison.Ordinal);
        Assert.Contains("value=\"page:2\"", window, StringComparison.Ordinal);
        Assert.Contains("Depuis Canva", window, StringComparison.Ordinal);
        Assert.Equal(3, files.Single(f => f.MediaId == MediaOf(after)).Page);
        Assert.Equal(25, after.DurationSeconds);
        Assert.Equal(ContentSettings.Fill, Applications.Read(after.Application, after.Settings)!.Fit);
    }

    [Fact]
    public async Task A_file_changed_in_Google_Drive_is_copied_again_and_the_list_waits_for_publish()
    {
        await using var host = SourcesHost(await postgres.CreateDatabaseAsync());
        var (client, horizon, id) = await ReadyAsync(host);
        using var added = await PickAsync(client, id, "image", "google-drive:drive-front");
        await SettledAsync(host, horizon);
        var before = MediaOf(Assert.Single(await ItemsAsync(host, horizon, id)));
        await PublishAsync(host, horizon, id);
        await GoogleSteps.FollowAsync(host, horizon);
        var quiet = await SettledAsync(host, horizon);

        host.Service<FakeGoogleFiles>().Change("drive-front", FakeGoogleFiles.Changed.AddDays(3));
        await GoogleSteps.FollowAsync(host, horizon);
        await SettledAsync(host, horizon);
        var after = MediaOf(Assert.Single(await ItemsAsync(host, horizon, id)));
        var playlist = await PlaylistAsync(host, horizon, id);

        Assert.Equal(before, Assert.Single(quiet).MediaId);
        Assert.NotEqual(before, after);
        Assert.NotEqual(playlist.PublishedRevision, playlist.DraftRevision);
    }

    [Fact]
    public async Task A_copy_refused_is_told_in_the_row_and_tried_again()
    {
        await using var host = SourcesHost(await postgres.CreateDatabaseAsync());
        var (client, horizon, id) = await ReadyAsync(host);
        host.Service<FakeGoogleFiles>().Drive.Refused["drive-front"] = true;
        using var added = await PickAsync(client, id, "image", "google-drive:drive-front");
        await SettledAsync(host, horizon);
        var item = Assert.Single(await ItemsAsync(host, horizon, id));
        var row = await PageAsync(client, $"/playlists/{id}");
        var draft = await DraftAsync(host, horizon, id);

        host.Service<FakeGoogleFiles>().Drive.Refused.Clear();
        using var retried = await ActAsync(client, id, item.Id, await VersionAsync(host, horizon, id), "retry");
        await SettledAsync(host, horizon);

        Assert.Contains("data-picked-problem", row, StringComparison.Ordinal);
        Assert.Contains("Réessayer", row, StringComparison.Ordinal);
        Assert.Empty(draft);
        Assert.Single(await DraftAsync(host, horizon, id));
    }

    [Fact]
    public async Task A_source_down_adds_nothing_and_leaves_the_other_tabs()
    {
        await using var host = SourcesHost(await postgres.CreateDatabaseAsync());
        var (client, horizon, id) = await ReadyAsync(host);
        host.Service<FakeCanvaDesigns>().Down = true;

        var tab = await PageAsync(client, $"/playlists/{id}?add=image&from=canva");
        using var refused = await PickAsync(client, id, "image", "canva:fake-week");
        var answer = await refused.Content.ReadAsStringAsync(Ct);

        Assert.Contains("data-source-state=\"down\"", tab, StringComparison.Ordinal);
        Assert.Contains("data-picker-tab=\"immich\"", tab, StringComparison.Ordinal);
        Assert.Contains("Canva ne répond pas.", System.Net.WebUtility.HtmlDecode(answer), StringComparison.Ordinal);
        Assert.Empty(await ItemsAsync(host, horizon, id));
        Assert.Empty(await FilesAsync(host, horizon));
    }

    [Fact]
    public async Task With_the_offer_full_a_new_copy_is_refused_and_one_already_there_is_not()
    {
        await using var host = SourcesHost(await postgres.CreateDatabaseAsync());
        var (client, horizon, id) = await ReadyAsync(host);
        using var added = await PickAsync(client, id, "image", Photo(0));
        await SettledAsync(host, horizon);
        await OnPlanAsync(host, horizon, Plan.Essential);
        await LimitsAsync(host, horizon, essential: new PlanLimits(500, 10, 0));

        using var refused = await PickAsync(client, id, "image", Photo(1));
        var answer = System.Net.WebUtility.HtmlDecode(await refused.Content.ReadAsStringAsync(Ct));
        using var known = await PickAsync(client, id, "image", Photo(0));

        Assert.Contains("Une nouvelle copie ne peut pas être gardée.", answer, StringComparison.Ordinal);
        Assert.Equal(2, (await ItemsAsync(host, horizon, id)).Count);
        Assert.Single(await FilesAsync(host, horizon));
    }

    [Fact]
    public async Task Once_the_source_is_uninstalled_its_copies_keep_playing()
    {
        await using var host = SourcesHost(await postgres.CreateDatabaseAsync());
        var (client, horizon, id) = await ReadyAsync(host);
        using var added = await PickAsync(client, id, "image", "canva:fake-week");
        await SettledAsync(host, horizon);

        using var removed = await PostAsync(client, "/settings/apps?uninstall=canva", "uninstall-app", ("app", "canva"));
        var window = await PageAsync(client, $"/playlists/{id}?add=image");

        Assert.DoesNotContain("data-picker-tab=\"canva\"", window, StringComparison.Ordinal);
        Assert.Contains("data-picker-tab=\"immich\"", window, StringComparison.Ordinal);
        Assert.Single(await DraftAsync(host, horizon, id));
    }

    [Fact]
    public async Task The_files_of_a_company_are_not_seen_by_another()
    {
        await using var host = SourcesHost(await postgres.CreateDatabaseAsync());
        var (client, horizon, id) = await ReadyAsync(host);
        using var added = await PickAsync(client, id, "image", Photo(0));
        var file = Assert.Single(await SettledAsync(host, horizon));

        var (other, alpina, list) = await ReadyAsync(host, "marc@alpina.test", "Alpina SA");
        using var same = await PickAsync(other, list, "image", Photo(0));
        var theirs = Assert.Single(await SettledAsync(host, alpina));
        using var foreign = await PickAsync(other, list, "image", file.Id.ToString());

        Assert.NotEqual(file.Id, theirs.Id);
        Assert.NotEqual(file.MediaId, theirs.MediaId);
        Assert.Single(await ItemsAsync(host, alpina, list));
    }

    /// <summary>An unused copy is deleted half an hour after it was made at the earliest.</summary>
    private static Task<int> AgeAsync(Accounts.AccountsHost host, Guid organization) =>
        InMediaAsync(host, organization, db => db.Items.ExecuteUpdateAsync(s => s.SetProperty(i => i.CreatedAt, i => i.CreatedAt.AddHours(-1)), Ct));

    private static Task<int> CopiesAsync(Accounts.AccountsHost host, Guid organization) => InMediaAsync(host, organization, db => db.Items.CountAsync(i => i.Attached, Ct));
}
