using Linkivi.Media.Contracts;
using Linkivi.Organizations.Contracts;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>The playlists of the current organization: list, create, rename, delete (spec listes.md); they are published from the Screens page.</summary>
internal sealed class PlaylistService(
    PlaylistsDbContext db, PlaylistAccess access, PlaylistChanges changes, IMediaLibrary library, IEnumerable<IPlaylistUsage> usages,
    Compositions.CompositionLibrary compositions, SceneContents sceneContents, Picked.PickedFiles picked, IActivityJournal journal, TimeProvider clock)
{
    /// <summary>All the playlists, by name; the page filters and sorts them (rule 5).</summary>
    public async Task<IReadOnlyList<PlaylistCard>> ListAsync(CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var playlists = await db.Playlists.OrderBy(p => p.Name).ThenBy(p => p.CreatedAt).ToListAsync(cancellationToken).ConfigureAwait(false);
        var items = (await db.Items.OrderBy(i => i.Position).ToListAsync(cancellationToken).ConfigureAwait(false)).ToLookup(i => i.PlaylistId);
        var showings = (await ShowingsAsync(cancellationToken).ConfigureAwait(false)).ToLookup(s => s.PlaylistId, s => s.Screen);
        var placeholders = await Picked.PickedFile.PlaceholdersAsync(db, cancellationToken).ConfigureAwait(false);
        var cards = new List<PlaylistCard>();
        foreach (var playlist in playlists)
        {
            var contents = items[playlist.Id].ToList();
            var mosaic = contents.Select(i => Applications.MediaOf(i.Application, i.Settings)).OfType<Guid>().Where(m => !placeholders.Contains(m)).Take(4).ToList();
            var screens = showings[playlist.Id].DistinctBy(s => s.Id).OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            cards.Add(new PlaylistCard(playlist.Id, playlist.Name, contents.Count, contents.Sum(i => i.DurationSeconds), screens.Count, mosaic)
            {
                Zones = screens.Select(s => s.ZoneId).Distinct().ToList(),
                Visible = screens.Where(s => access.Sees(s.ZoneId)).ToList(),
                HasVideo = contents.Any(i => i.Application is Applications.Video or Applications.VideoSlides),
                UpdatedAt = playlist.UpdatedAt,
            });
        }

        return cards;
    }

    public async Task<PlaylistView?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.DemandView();
        if (await db.Playlists.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, cancellationToken).ConfigureAwait(false) is not { } playlist)
        {
            return null;
        }

        var items = await db.Items.AsNoTracking().Where(i => i.PlaylistId == id).OrderBy(i => i.Position).ToListAsync(cancellationToken).ConfigureAwait(false);
        var mediaIds = items.Where(i => i.Application != Applications.Composition).SelectMany(i => Applications.MediaUsedBy(i.Application, i.Settings)).ToList();
        var origins = await picked.ViewsAsync(mediaIds, cancellationToken).ConfigureAwait(false);
        var media = await library.FindAsync(mediaIds, cancellationToken).ConfigureAwait(false);
        var used = items.Select(i => Applications.CompositionOf(i.Application, i.Settings)).OfType<Guid>().Distinct().ToList();
        var pages = await db.Library.AsNoTracking().Where(c => used.Contains(c.Id)).ToDictionaryAsync(c => c.Id, cancellationToken).ConfigureAwait(false);
        var uses = used.Count == 0 ? new Dictionary<Guid, List<Compositions.PlaylistRef>>() : await compositions.UsesAsync(cancellationToken).ConfigureAwait(false);
        var scenes = items.Any(i => i.Application == Applications.Scene)
            ? (await sceneContents.ListAsync(cancellationToken).ConfigureAwait(false)).ToDictionary(s => s.Id)
            : [];
        var webPages = items.Any(i => i.Application == Applications.HtmlPage)
            ? await db.HtmlPages.AsNoTracking().ToDictionaryAsync(p => p.Id, cancellationToken).ConfigureAwait(false)
            : [];
        var contents = new List<ContentView>();
        var startsAt = 0;
        foreach (var item in items)
        {
            var settings = Applications.Read(item.Application, item.Settings) ?? new ContentSettings();
            var slides = Applications.ReadSlideshow(item.Application, item.Settings);
            var rss = Applications.ReadRss(item.Application, item.Settings);
            var weather = Applications.ReadWeather(item.Application, item.Settings);
            var canva = Applications.ReadCanva(item.Application, item.Settings);
            var google = Applications.ReadGooglePages(item.Application, item.Settings);
            var sheet = Applications.ReadGoogleSheets(item.Application, item.Settings);
            var drive = Applications.ReadGoogleDrive(item.Application, item.Settings);
            var album = Applications.ReadImmich(item.Application, item.Settings);
            var html = Applications.ReadHtmlPage(item.Application, item.Settings);
            var written = html is null ? null : webPages.GetValueOrDefault(html.PageId);
            var mediaId = Applications.MediaOf(item.Application, item.Settings);
            var image = mediaId is { } known && media.TryGetValue(known, out var found) ? found : null;
            var origin = mediaId is { } shown && (slides is not null || item.Application is Applications.Image or Applications.Video) ? origins.GetValueOrDefault(shown) : null;
            var mediaName = origin?.Name ?? image?.Name ?? "";
            var compositionId = Applications.CompositionOf(item.Application, item.Settings);
            var composition = compositionId is { } cid ? pages.GetValueOrDefault(cid) : null;
            var scene = SceneContents.SceneOf(item.Application, item.Settings) is { } sid ? scenes.GetValueOrDefault(sid) : null;
            var page = composition is null ? null : Applications.ReadDocument(composition.Document);
            contents.Add(new ContentView(
                item.Id, item.Application, item.DurationSeconds, startsAt, mediaId, scene?.Name ?? composition?.Name ?? rss?.NameShown ?? weather?.Name ?? weather?.Location ?? canva?.NameShown ?? google?.NameShown ?? sheet?.NameShown ?? drive?.NameShown ?? album?.NameShown ?? html?.Name ?? written?.Name ?? slides?.Name ?? settings.Name ?? mediaName,
                image?.Width ?? page?.W ?? canva?.Width ?? google?.Width ?? 0, image?.Height ?? page?.H ?? canva?.Height ?? google?.Height ?? 0,
                image?.Duration, mediaName, settings)
            {
                CompositionId = compositionId,
                SceneId = SceneContents.SceneOf(item.Application, item.Settings),
                Scene = scene,
                Slides = slides,
                Picked = origin,
                Rss = rss,
                Weather = weather,
                Canva = canva,
                GoogleSlides = google as GoogleSlidesSettings,
                GoogleDocs = google as GoogleDocsSettings,
                GoogleSheets = sheet,
                GoogleDrive = drive,
                Immich = album,
                HtmlPage = html,
                HtmlPageName = written?.Name,
                HtmlDocumentId = written?.DocumentId,
                Clips = slides is null ? [] : slides.Media.Select(m => ClipOf(m, media.GetValueOrDefault(m.MediaId), origins.GetValueOrDefault(m.MediaId))).OfType<SlideClip>().ToList(),
                Page = composition?.Document,
                AlsoIn = compositionId is { } shared ? (uses.GetValueOrDefault(shared) ?? []).Where(l => l.Id != id).Select(l => l.Name).ToList() : [],
            });
            startsAt += item.DurationSeconds;
        }

        var screens = await ScreensAsync(id, cancellationToken).ConfigureAwait(false);
        return new PlaylistView(playlist.Id, playlist.Name, playlist.Version, contents, screens);
    }

    /// <summary>A media of a slideshow, or a file still being prepared, whose length is not known yet; null for a media that is gone.</summary>
    private static SlideClip? ClipOf(SlideshowMedia slide, MediaSummary? media, Picked.PickedView? origin) =>
        media is not null ? new SlideClip(slide, origin?.Name ?? media.Name, media.Width, media.Height, Applications.LengthOf(media.Duration)) { Picked = origin }
        : origin is not null ? new SlideClip(slide, origin.Name, 0, 0, 0) { Picked = origin }
        : null;

    public async Task<(PlaylistOutcome Outcome, Guid Id)> CreateAsync(string? name, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        if (Check(name, out var trimmed) is { } refused)
        {
            return (refused, Guid.Empty);
        }

        var now = clock.GetUtcNow();
        var playlist = new Playlist { Id = Guid.CreateVersion7(), Name = trimmed, CreatedAt = now, UpdatedAt = now, CreatedBy = access.AccountId };
        db.Playlists.Add(playlist);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await journal.RecordAsync(new Activity(ActivityKind.PlaylistCreated, playlist.Name, playlist.Id), cancellationToken).ConfigureAwait(false);
        return (PlaylistOutcome.Done, playlist.Id);
    }

    public Task<PlaylistOutcome> RenameAsync(Guid id, string? name, uint version, CancellationToken cancellationToken = default)
    {
        if (Check(name, out var trimmed) is { } refused)
        {
            return Task.FromResult(refused);
        }

        return changes.ApplyAsync(id, version, (playlist, _) =>
        {
            playlist.Name = trimmed;
            return Task.FromResult(PlaylistOutcome.Done);
        }, touchesDraft: false, cancellationToken);
    }

    /// <summary>Refused while a screen shows the playlist (rule 11).</summary>
    public async Task<PlaylistOutcome> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        if (await db.Playlists.SingleOrDefaultAsync(p => p.Id == id, cancellationToken).ConfigureAwait(false) is not { } playlist)
        {
            return PlaylistOutcome.NotFound;
        }

        if ((await ScreensAsync(id, cancellationToken).ConfigureAwait(false)).Count > 0)
        {
            return PlaylistOutcome.InUse;
        }

        db.Playlists.Remove(playlist);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await journal.RecordAsync(new Activity(ActivityKind.PlaylistDeleted, playlist.Name, playlist.Id), cancellationToken).ConfigureAwait(false);
        return PlaylistOutcome.Done;
    }

    public async Task<IReadOnlyList<PlaylistScreen>> ScreensAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var screens = new List<PlaylistScreen>();
        foreach (var usage in usages)
        {
            screens.AddRange(await usage.ScreensAsync(id, cancellationToken).ConfigureAwait(false));
        }

        return screens.DistinctBy(s => s.Id).OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>Every screen that shows a playlist, once per playlist (listes.md, rule 17).</summary>
    public async Task<IReadOnlyList<PlaylistShowing>> ShowingsAsync(CancellationToken cancellationToken = default)
    {
        var showings = new List<PlaylistShowing>();
        foreach (var usage in usages)
        {
            showings.AddRange(await usage.ShowingsAsync(cancellationToken).ConfigureAwait(false));
        }

        return showings;
    }

    private static PlaylistOutcome? Check(string? name, out string trimmed)
    {
        trimmed = name?.Trim() ?? "";
        return trimmed.Length == 0 ? PlaylistOutcome.NameMissing
            : trimmed.Length > Playlist.NameMaxLength ? PlaylistOutcome.NameTooLong
            : null;
    }
}
