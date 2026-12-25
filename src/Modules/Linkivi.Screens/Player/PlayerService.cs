using Linkivi.Feeds.Contracts;
using Linkivi.Weather.Contracts;
using Linkivi.Media.Contracts;
using Linkivi.Organizations.Contracts;
using Linkivi.Playlists.Contracts;
using Linkivi.Screens.Scenes;
using Linkivi.Screens.Schedules;
using Linkivi.Screens.Widgets;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens.Player;

/// <summary>What a paired device reads and tells, within its screen's organization (ADR 0010).</summary>
internal sealed class PlayerService(
    ScreensDbContext db, IPublishedPlaylists playlists, IMediaLibrary library, IOrganizationDirectory organizations, IFeeds feeds, TimeProvider clock, PlayerBuild build,
    IOffers offers, IHtmlDocuments pages)
{
    /// <summary>The most blocked pages a sign of life may name.</summary>
    private const int BlockedMax = 50;

    /// <summary>
    /// The published name, format, playlist or scene and agenda: the programmed playlists come with their images (ADR 0020), a scene with the
    /// loop of each part and its widgets in place of the screen's (scenes.md, rules 11 and 15; ADR 0027); a scene played as a content comes
    /// with its parts, the widgets staying the screen's (rule 18).
    /// </summary>
    public async Task<PlayerState> StateAsync(Screen screen, CancellationToken cancellationToken = default)
    {
        if (await offers.CurrentAsync(cancellationToken).ConfigureAwait(false) is { Suspended: true })
        {
            return await SuspendedAsync(screen, cancellationToken).ConfigureAwait(false);
        }

        var shown = await PlaylistsAsync(screen, cancellationToken).ConfigureAwait(false);
        var own = screen.PublishedPlaylistId is { } id ? shown.GetValueOrDefault(id) : null;
        var agenda = Agenda.Read(screen.PublishedAgenda);
        var scenes = SceneRules.Read(screen.PublishedScenes);
        var shape = screen.PublishedShape;
        var split = SceneRules.Split(shape.Orientation);
        var revision = ScreenRevision.Of(
            screen.PublishedName, screen.PublishedPlaylistId, own?.Revision, shape, screen.PublishedAgenda, p => shown.GetValueOrDefault(p)?.Revision, screen.AwakeUntil,
            screen.PublishedWidgets, screen.PublishedSync, screen.PublishedSceneId, screen.PublishedScenes, ScreenRevision.Standby(screen, clock.GetUtcNow()));
        var organization = await organizations.CurrentAsync(cancellationToken).ConfigureAwait(false);
        var screenWidgets = WidgetRules.Read(screen.PublishedWidgets);
        var scene = scenes.FirstOrDefault(s => s.Id == screen.PublishedSceneId);
        PlayerScene? Played(Guid id) => scenes.FirstOrDefault(f => f.Id == id) is { } frozen && Loops(frozen, shown) is var (first, played)
            ? new PlayerScene(split, played ?? [new PlayerPart(1, first)])
            : null;
        var (images, parts) = scene is null ? (Images(own, Played), null) : Loops(scene, shown);
        var widgets = scene is null ? screenWidgets : WidgetRules.Read(scene.Widgets);
        var state = new PlayerState(screen.PublishedName, revision, images, shape.IsPortrait ? PlayerState.Portrait : PlayerState.Landscape, shape.Degrees)
        {
            SettingsCode = organization?.ScreenSettingsCode,
            Build = build.Current,
            Language = organization?.Language,
            Sync = screen.PublishedSync ? true : null,
            MirrorX = shape.MirrorX ? true : null,
            MirrorY = shape.MirrorY ? true : null,
            ServerTime = screen.PublishedSync ? clock.GetUtcNow().ToUnixTimeMilliseconds() : null,
            Parts = parts,
            Split = parts is null ? null : split,
            Sleep = screen.SleepsByHand(clock.GetUtcNow()) ? new PlayerSleep(screen.SleepUntil) : null,
        };
        var slotWidgets = agenda.Select(s => s.Scene is { } programmed
            ? scenes.FirstOrDefault(f => f.Id == programmed) is { } frozen ? WidgetRules.Read(frozen.Widgets) : []
            : s.IsSleep ? widgets : screenWidgets).ToList();
        if (agenda.Count == 0 && widgets.Count == 0 && slotWidgets.All(w => w.Count == 0))
        {
            return state;
        }

        var zone = organization?.TimeZone ?? "UTC";
        state = state with { TimeZone = zone, Widgets = widgets.Count == 0 ? null : widgets };
        if (agenda.Count == 0)
        {
            return state;
        }

        return state with
        {
            Slots = agenda.Select((s, i) =>
            {
                var frozen = s.Scene is { } programmed ? scenes.FirstOrDefault(f => f.Id == programmed) : null;
                var (slotImages, slotParts) = frozen is not null ? Loops(frozen, shown)
                    : s.Playlist is { } p ? (Images(shown.GetValueOrDefault(p), Played), null) : ([], null);
                return new PlayerSlot(s.Days, s.Start, s.End, s.From, s.To, slotImages, s.IsSleep)
                {
                    Parts = slotParts,
                    Split = slotParts is null ? null : split,
                    Widgets = slotWidgets[i].SequenceEqual(widgets) ? null : slotWidgets[i],
                };
            }).ToList(),
            AwakeUntil = screen.AwakeUntil,
        };
    }

    /// <summary>
    /// The screen of a suspended organization shows « Compte suspendu » in place of its content (facturation.md, rule 4; ADR 0033); a player
    /// that does not know <see cref="PlayerState.Suspended"/> shows its neutral screen, the loop being empty.
    /// </summary>
    private async Task<PlayerState> SuspendedAsync(Screen screen, CancellationToken cancellationToken)
    {
        var organization = await organizations.CurrentAsync(cancellationToken).ConfigureAwait(false);
        var shape = screen.PublishedShape;
        return new PlayerState(screen.PublishedName, "suspended", [], shape.IsPortrait ? PlayerState.Portrait : PlayerState.Landscape, shape.Degrees)
        {
            Suspended = true,
            SettingsCode = organization?.ScreenSettingsCode,
            Build = build.Current,
            Language = organization?.Language,
            MirrorX = shape.MirrorX ? true : null,
            MirrorY = shape.MirrorY ? true : null,
        };
    }

    /// <summary>
    /// The loop of the first part, and the parts of a scene split in 2 or 3 (null for a full scene); a fixed part loops its media alone
    /// (rule 7 bis).
    /// </summary>
    private static (List<PlayerImage> Images, IReadOnlyList<PlayerPart>? Parts) Loops(FrozenScene scene, Dictionary<Guid, PublishedPlaylist> shown)
    {
        List<PlayerImage> Loop(int index) =>
            scene.Fixed is { } fixedParts && index < fixedParts.Count && fixedParts[index] is { } fixedMedia
                ? SceneRules.FixedContent(fixedMedia) is { } content ? Images(content).ToList() : []
                : scene.Parts[index] is { } playlist ? Images(shown.GetValueOrDefault(playlist)) : [];
        var loops = scene.Parts.Select((_, index) => Loop(index)).ToList();
        var first = loops.Count > 0 ? loops[0] : [];
        if (loops.Count < 2)
        {
            return (first, null);
        }

        var weights = SceneRules.Weights(scene.Layout);
        return (first, loops.Select((loop, i) => new PlayerPart(i < weights.Count ? weights[i] : 1, i == 0 ? loop : Muted(loop))).ToList());
    }

    /// <summary>Only the first part of a scene has sound (scenes.md, rule 15).</summary>
    private static List<PlayerImage> Muted(List<PlayerImage> loop) => loop.Select(i => i.Volume == 0 ? i : i with { Volume = 0 }).ToList();

    public async Task<string> RevisionAsync(Screen screen, CancellationToken cancellationToken = default) =>
        (await StateAsync(screen, cancellationToken).ConfigureAwait(false)).Revision;

    public Task HeartbeatAsync(Screen screen, PlayerHeartbeat heartbeat, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var type = Cut(heartbeat.Type);
        var version = Cut(heartbeat.Version);
        var revision = Cut(heartbeat.Revision);
        var system = Cut(heartbeat.System);
        var update = heartbeat.Update is { Length: <= 16 } mode ? mode : null;
        var blocked = heartbeat.BlockedPages is { Count: > 0 } said ? said.Distinct().Take(BlockedMax).ToArray() : null;
        return db.Contacts.Where(c => c.ScreenId == screen.Id).ExecuteUpdateAsync(
            set => set.SetProperty(c => c.LastSeenAt, now)
                .SetProperty(c => c.PlayerType, type)
                .SetProperty(c => c.PlayerVersion, version)
                .SetProperty(c => c.System, system)
                .SetProperty(c => c.UpdateMode, update)
                .SetProperty(c => c.BlockedPages, blocked)
                .SetProperty(c => c.ConfirmedRevision, revision),
            cancellationToken);
    }

    /// <summary>An image or a video of a playlist the screen shows, its own or a programmed one, and nothing else.</summary>
    public async Task<MediaFile?> MediaAsync(Screen screen, Guid mediaId, CancellationToken cancellationToken = default)
    {
        return await ShowsAsync(screen, mediaId, cancellationToken).ConfigureAwait(false)
            ? await library.OpenAsync(mediaId, cancellationToken).ConfigureAwait(false)
            : null;
    }

    private async Task<bool> ShowsAsync(Screen screen, Guid mediaId, CancellationToken cancellationToken)
    {
        var shown = await PlaylistsAsync(screen, cancellationToken).ConfigureAwait(false);
        return shown.Values.Any(p => p.Contents.Any(c => c.MediaId == mediaId || c.Media.Contains(mediaId)))
            || SceneRules.Read(screen.PublishedScenes).Any(s => s.Media.Contains(mediaId));
    }

    /// <summary>The package of a page that a playlist of the screen shows, and nothing else (ADR 0053).</summary>
    public async Task<Stream?> PageAsync(Screen screen, Guid documentId, CancellationToken cancellationToken = default) =>
        (await PlaylistsAsync(screen, cancellationToken).ConfigureAwait(false)).Values.Any(p => p.Contents.Any(c => c.Html?.DocumentId == documentId))
            ? await pages.OpenAsync(documentId, cancellationToken).ConfigureAwait(false)
            : null;

    /// <summary>Where the screen downloads a media it shows (ADR 0041); null for any other.</summary>
    public async Task<PlayerMediaLink?> MediaLinkAsync(Screen screen, Guid mediaId, CancellationToken cancellationToken = default) =>
        await ShowsAsync(screen, mediaId, cancellationToken).ConfigureAwait(false)
            ? new PlayerMediaLink((await library.LinkAsync(mediaId, cancellationToken).ConfigureAwait(false))?.ToString())
            : null;

    /// <summary>The latest articles of a feed that a playlist of the screen shows, by its key (ADR 0024); null for any other.</summary>
    public async Task<PlayerNews?> NewsAsync(Screen screen, string key, CancellationToken cancellationToken = default)
    {
        if (await FeedOfAsync(screen, key, cancellationToken).ConfigureAwait(false) is not { } address
            || await feeds.LatestAsync(address, cancellationToken).ConfigureAwait(false) is not { } news)
        {
            return null;
        }

        return new PlayerNews(news.Title, news.Articles.Select(a => new PlayerArticle(
            a.Title, a.Summary, a.PublishedAt, a.Link, a.Image is { } image ? $"{FeedUrl(address)}/images/{image}" : null)).ToList());
    }

    /// <summary>The image of an article of a feed that the screen shows.</summary>
    public async Task<FeedImage?> FeedImageAsync(Screen screen, string key, string image, CancellationToken cancellationToken = default) =>
        await FeedOfAsync(screen, key, cancellationToken).ConfigureAwait(false) is { } address
            ? await feeds.ImageAsync(address, image, cancellationToken).ConfigureAwait(false)
            : null;

    /// <summary>
    /// Whether the screen shows the forecast of this point in a Météo content or a Météo element of a composition it plays (applications.md,
    /// rule 75; compositions.md, rule 11 quater); its
    /// widgets are read by <see cref="PlayerWeatherService"/>.
    /// </summary>
    public async Task<bool> ShowsWeatherAsync(Screen screen, string key, CancellationToken cancellationToken = default) =>
        (await PlaylistsAsync(screen, cancellationToken).ConfigureAwait(false)).Values
            .SelectMany(p => p.Contents)
            .SelectMany(c => c.Weather is { } weather ? [WeatherPoint.KeyOf(weather.Latitude, weather.Longitude)] : c.Page is { } page ? PlayerPages.Weathers(page) : [])
            .Concat(SceneRules.Read(screen.PublishedScenes).SelectMany(s => s.Fixed ?? []).SelectMany(f => f?.Page is { } page ? PlayerPages.Weathers(page) : []))
            .Contains(key);

    /// <summary>The table of a Google Sheets content the screen shows, by its key (applications.md, rule 128); null for any other.</summary>
    public async Task<TableShow?> TableOfAsync(Screen screen, string key, CancellationToken cancellationToken = default) =>
        (await PlaylistsAsync(screen, cancellationToken).ConfigureAwait(false)).Values
            .SelectMany(p => p.Contents).Select(c => c.Table).OfType<TableShow>().FirstOrDefault(t => PlayerTableService.KeyOf(t) == key);

    /// <summary>The address of a feed the screen shows by its key: a content or a composition element of its playlists, or its published feed widget.</summary>
    private async Task<string?> FeedOfAsync(Screen screen, string key, CancellationToken cancellationToken)
    {
        var contents = (await PlaylistsAsync(screen, cancellationToken).ConfigureAwait(false)).Values
            .SelectMany(p => p.Contents)
            .SelectMany(c => c.Feed is { } feed ? [feed.Address] : c.Page is { } page ? PlayerPages.Feeds(page) : [])
            .Concat(SceneRules.Read(screen.PublishedScenes).SelectMany(s => s.Fixed ?? []).SelectMany(f => f?.Page is { } page ? PlayerPages.Feeds(page) : []));
        if (contents.FirstOrDefault(a => FeedAddress.KeyOf(a) == key) is { } address)
        {
            return address;
        }

        var url = $"{PlayerEndpoints.Prefix}/feeds/{key}";
        var scenes = SceneRules.Read(screen.PublishedScenes).Where(s => WidgetRules.Read(s.Widgets).Any(w => w.Feed == url)).Select(s => (Guid?)s.Id).ToList();
        if (!WidgetRules.Read(screen.PublishedWidgets).Any(w => w.Feed == url) && scenes.Count == 0)
        {
            return null;
        }

        var widgets = await db.PlacedWidgets.AsNoTracking()
            .Where(w => (w.ScreenId == screen.Id || scenes.Contains(w.SceneId)) && w.Kind == WidgetKind.Rss).ToListAsync(cancellationToken).ConfigureAwait(false);
        return widgets.Select(w => w.Settings.Address).FirstOrDefault(a => FeedAddress.KeyOf(a) == key);
    }

    /// <summary>
    /// The entries of a playlist; a Scene content becomes the scene drawn by <paramref name="scene"/>, and is left out when it gives none (a
    /// scene gone, or a part's playlist, which plays no scene: rule 7 ter).
    /// </summary>
    private static List<PlayerImage> Images(PublishedPlaylist? playlist, Func<Guid, PlayerScene?>? scene = null) =>
        playlist?.Contents.SelectMany(c => c.Application == PublishedContent.Scene
            ? c.SceneId is { } id && scene?.Invoke(id) is { } played ? [new PlayerImage("", c.DurationSeconds) { Scene = played }] : []
            : Images(c)).ToList() ?? [];

    private static IEnumerable<PlayerImage> Images(PublishedContent content) =>
        new[] { content }
            .Where(c => (c.Application is PublishedContent.Image or PublishedContent.Video && c.MediaId is not null)
                || (c.Application == PublishedContent.Composition && c.Page is not null)
                || (c.Application == PublishedContent.Rss && c.Feed is not null)
                || c.Weather is not null
                || c.Table is not null
                || c.Document is not null
                || c.Html is not null)
            .Select(c => c.Application == PublishedContent.Composition
                ? new PlayerImage("", c.DurationSeconds, Composition: PlayerPages.WithAddresses(c.Page!, MediaUrl, FeedUrl), Media: c.Media.Select(MediaUrl).ToList())
                : c.Weather is { } weather
                ? new PlayerImage("", c.DurationSeconds, From: c.Look.From, To: c.Look.To)
                {
                    Weather = new PlayerWeatherShow(
                        WidgetRules.WeatherUrl(WeatherPoint.KeyOf(weather.Latitude, weather.Longitude)), weather.Place, weather.Presentation, weather.Wind,
                        weather.Rain, weather.Humidity, weather.Time, weather.Unit, weather.Look),
                }
                : c.Table is { } table
                ? new PlayerImage("", c.DurationSeconds, From: c.Look.From, To: c.Look.To)
                {
                    Table = new PlayerTableShow(
                        PlayerTableService.Url(PlayerTableService.KeyOf(table)), table.Title, table.Header, table.RowsPerPage, table.SecondsPerPage, table.Time, table.Look),
                }
                : c.Document is { } document
                ? new PlayerImage("", c.DurationSeconds, From: c.Look.From, To: c.Look.To, Media: c.Media.Select(MediaUrl).ToList())
                {
                    Document = new PlayerDocument(
                        document.Pages.Select(p => new PlayerDocumentPage(MediaUrl(p.MediaId), p.Ratio, p.Left, p.Top, p.Right, p.Bottom)).ToList(),
                        document.Layout, document.SecondsPerView, document.Background),
                }
                : c.Html is { } html
                ? new PlayerImage(
                    "", c.DurationSeconds, Volume: 100, From: c.Look.From, To: c.Look.To, Media: [PageUrl(html.DocumentId)], Transition: c.Transition, TransitionSpeed: c.TransitionSpeed)
                {
                    Html = new PlayerHtmlPage(PageUrl(html.DocumentId), html.Reload),
                }
                : c.Feed is { } feed
                ? new PlayerImage("", c.DurationSeconds, From: c.Look.From, To: c.Look.To, Feed: new PlayerFeed(
                    FeedUrl(feed.Address), feed.Presentation, feed.Articles, feed.SecondsPerArticle, feed.Image, feed.Summary, feed.Date, feed.Source, feed.Qr, feed.Look))
                : new PlayerImage(
                    MediaUrl(c.MediaId!.Value), c.DurationSeconds, c.Application == PublishedContent.Video, c.Look.Fit, c.Look.Background,
                    c.Look.FocusX, c.Look.FocusY, c.Look.Motion, c.Look.Start, c.Look.End, c.Look.Volume, c.Look.From, c.Look.To,
                    Transition: c.Transition, Shuffle: c.Shuffle, TransitionSpeed: c.TransitionSpeed));

    private static string PageUrl(Guid document) => $"{PlayerEndpoints.Prefix}/pages/{document:D}";

    private static string MediaUrl(Guid media) => $"{PlayerEndpoints.Prefix}/media/{media:D}";

    private static string FeedUrl(string address) => WidgetRules.FeedUrl(address);

    /// <summary>The published playlists the screen shows: its own, those of its agenda and those of the parts of its scenes.</summary>
    private async Task<Dictionary<Guid, PublishedPlaylist>> PlaylistsAsync(Screen screen, CancellationToken cancellationToken)
    {
        var ids = new[] { screen.PublishedPlaylistId }.OfType<Guid>().Concat(Agenda.Read(screen.PublishedAgenda).Select(s => s.Playlist).OfType<Guid>())
            .Concat(SceneRules.Read(screen.PublishedScenes).SelectMany(s => s.Parts).OfType<Guid>()).Distinct();
        var shown = new Dictionary<Guid, PublishedPlaylist>();
        foreach (var id in ids)
        {
            if (await playlists.FindAsync(id, cancellationToken).ConfigureAwait(false) is { } playlist)
            {
                shown[id] = playlist;
            }
        }

        return shown;
    }

    private static string? Cut(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : text.Trim()[..Math.Min(text.Trim().Length, ScreenContact.TextMaxLength)];
}
