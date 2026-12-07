using Linkivi.Feeds.Contracts;
using Linkivi.Media.Contracts;
using Linkivi.Organizations.Contracts;
using Linkivi.Playlists.Contracts;
using Linkivi.Screens.Schedules;
using Linkivi.Screens.Widgets;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens.Player;

/// <summary>What a paired device reads and tells, within its screen's organization (ADR 0010).</summary>
internal sealed class PlayerService(
    ScreensDbContext db, IPublishedPlaylists playlists, IMediaLibrary library, IOrganizationDirectory organizations, IFeeds feeds, TimeProvider clock)
{
    /// <summary>The published name, format, playlist and agenda: the programmed playlists come with their images (ADR 0020).</summary>
    public async Task<PlayerState> StateAsync(Screen screen, CancellationToken cancellationToken = default)
    {
        var shown = await PlaylistsAsync(screen, cancellationToken).ConfigureAwait(false);
        var own = screen.PublishedPlaylistId is { } id ? shown.GetValueOrDefault(id) : null;
        var agenda = Agenda.Read(screen.PublishedAgenda);
        var shape = screen.PublishedShape;
        var revision = ScreenRevision.Of(
            screen.PublishedName, screen.PublishedPlaylistId, own?.Revision, shape, screen.PublishedAgenda, p => shown.GetValueOrDefault(p)?.Revision, screen.AwakeUntil,
            screen.PublishedWidgets, screen.PublishedSync);
        var organization = await organizations.CurrentAsync(cancellationToken).ConfigureAwait(false);
        var state = new PlayerState(screen.PublishedName, revision, Images(own), shape.IsPortrait ? PlayerState.Portrait : PlayerState.Landscape, shape.Degrees)
        {
            SettingsCode = organization?.ScreenSettingsCode,
            Sync = screen.PublishedSync ? true : null,
            MirrorX = shape.MirrorX ? true : null,
            MirrorY = shape.MirrorY ? true : null,
            ServerTime = screen.PublishedSync ? clock.GetUtcNow().ToUnixTimeMilliseconds() : null,
        };
        var widgets = WidgetRules.Read(screen.PublishedWidgets);
        if (agenda.Count == 0 && widgets.Count == 0)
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
            Slots = agenda.Select(s => new PlayerSlot(
                s.Days, s.Start, s.End, s.From, s.To, s.Playlist is { } p ? Images(shown.GetValueOrDefault(p)) : [], s.IsSleep)).ToList(),
            AwakeUntil = screen.AwakeUntil,
        };
    }

    public async Task<string> RevisionAsync(Screen screen, CancellationToken cancellationToken = default) =>
        (await StateAsync(screen, cancellationToken).ConfigureAwait(false)).Revision;

    public Task HeartbeatAsync(Screen screen, PlayerHeartbeat heartbeat, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var type = Cut(heartbeat.Type);
        var version = Cut(heartbeat.Version);
        var revision = Cut(heartbeat.Revision);
        return db.Contacts.Where(c => c.ScreenId == screen.Id).ExecuteUpdateAsync(
            set => set.SetProperty(c => c.LastSeenAt, now)
                .SetProperty(c => c.PlayerType, type)
                .SetProperty(c => c.PlayerVersion, version)
                .SetProperty(c => c.ConfirmedRevision, revision),
            cancellationToken);
    }

    /// <summary>An image or a video of a playlist the screen shows, its own or a programmed one, and nothing else.</summary>
    public async Task<MediaFile?> MediaAsync(Screen screen, Guid mediaId, CancellationToken cancellationToken = default)
    {
        var shown = await PlaylistsAsync(screen, cancellationToken).ConfigureAwait(false);
        return shown.Values.Any(p => p.Contents.Any(c => c.MediaId == mediaId || c.Media.Contains(mediaId)))
            ? await library.OpenAsync(mediaId, cancellationToken).ConfigureAwait(false)
            : null;
    }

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

    /// <summary>The address of a feed the screen shows by its key: a content or a composition element of its playlists, or its published feed widget.</summary>
    private async Task<string?> FeedOfAsync(Screen screen, string key, CancellationToken cancellationToken)
    {
        var contents = (await PlaylistsAsync(screen, cancellationToken).ConfigureAwait(false)).Values
            .SelectMany(p => p.Contents)
            .SelectMany(c => c.Feed is { } feed ? [feed.Address] : c.Page is { } page ? PlayerPages.Feeds(page) : []);
        if (contents.FirstOrDefault(a => FeedAddress.KeyOf(a) == key) is { } address)
        {
            return address;
        }

        var url = $"{PlayerEndpoints.Prefix}/feeds/{key}";
        if (!WidgetRules.Read(screen.PublishedWidgets).Any(w => w.Feed == url))
        {
            return null;
        }

        var widgets = await db.PlacedWidgets.AsNoTracking().Where(w => w.ScreenId == screen.Id && w.Kind == WidgetKind.Rss).ToListAsync(cancellationToken).ConfigureAwait(false);
        return widgets.Select(w => w.Settings.Address).FirstOrDefault(a => FeedAddress.KeyOf(a) == key);
    }

    private static List<PlayerImage> Images(PublishedPlaylist? playlist) =>
        playlist?.Contents
            .Where(c => (c.Application is PublishedContent.Image or PublishedContent.Video && c.MediaId is not null)
                || (c.Application == PublishedContent.Composition && c.Page is not null)
                || (c.Application == PublishedContent.Rss && c.Feed is not null))
            .Select(c => c.Application == PublishedContent.Composition
                ? new PlayerImage("", c.DurationSeconds, Composition: PlayerPages.WithAddresses(c.Page!, MediaUrl, FeedUrl), Media: c.Media.Select(MediaUrl).ToList())
                : c.Feed is { } feed
                ? new PlayerImage("", c.DurationSeconds, From: c.Look.From, To: c.Look.To, Feed: new PlayerFeed(
                    FeedUrl(feed.Address), feed.Presentation, feed.Articles, feed.SecondsPerArticle, feed.Image, feed.Summary, feed.Date, feed.Source, feed.Qr, feed.Look))
                : new PlayerImage(
                    MediaUrl(c.MediaId!.Value), c.DurationSeconds, c.Application == PublishedContent.Video, c.Look.Fit, c.Look.Background,
                    c.Look.FocusX, c.Look.FocusY, c.Look.Motion, c.Look.Start, c.Look.End, c.Look.Volume, c.Look.From, c.Look.To,
                    Transition: c.Transition, Shuffle: c.Shuffle))
            .ToList() ?? [];

    private static string MediaUrl(Guid media) => $"{PlayerEndpoints.Prefix}/media/{media:D}";

    private static string FeedUrl(string address) => WidgetRules.FeedUrl(address);

    /// <summary>The published playlists the screen shows: its own and those of its agenda.</summary>
    private async Task<Dictionary<Guid, PublishedPlaylist>> PlaylistsAsync(Screen screen, CancellationToken cancellationToken)
    {
        var ids = new[] { screen.PublishedPlaylistId }.OfType<Guid>().Concat(Agenda.Read(screen.PublishedAgenda).Select(s => s.Playlist).OfType<Guid>()).Distinct();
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
