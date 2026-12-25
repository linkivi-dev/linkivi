using Linkivi.Accounts.Contracts;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>The playlists as the screens read and publish them (spec listes.md, rules 6 and 7; ecrans.md, rule 17).</summary>
internal sealed class PublishedPlaylists(PlaylistsDbContext db, PlaylistChanges changes, ISignedInPerson person, TimeProvider clock) : IPublishedPlaylists, IPlaylistPublisher
{
    public async Task<IReadOnlyList<PlaylistSummary>> ListAsync(CancellationToken cancellationToken = default)
    {
        var items = (await db.Items.AsNoTracking().OrderBy(i => i.Position).Select(i => new { i.PlaylistId, i.Application, i.Settings })
            .ToListAsync(cancellationToken).ConfigureAwait(false)).ToLookup(i => i.PlaylistId);
        var placeholders = await Picked.PickedFile.PlaceholdersAsync(db, cancellationToken).ConfigureAwait(false);
        return (await db.Playlists.OrderBy(p => p.Name).ThenBy(p => p.CreatedAt)
            .Select(p => new PlaylistSummary(p.Id, p.Name, p.PublishedRevision, p.PublishedRevision != p.DraftRevision))
            .ToListAsync(cancellationToken).ConfigureAwait(false))
            .Select(p => p with
            {
                Scenes = items[p.Id].Select(i => SceneContents.SceneOf(i.Application, i.Settings)).OfType<Guid>().Distinct().ToList(),
                Cover = items[p.Id].Select(i => Applications.MediaOf(i.Application, i.Settings)).FirstOrDefault(m => m is { } media && !placeholders.Contains(media)),
                Contents = items[p.Id].Count(),
            }).ToList();
    }

    public async Task<PublishedPlaylist?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var playlist = await db.Playlists.AsNoTracking()
            .Where(p => p.Id == id && p.PublishedRevision != null)
            .Select(p => new { p.Name, Revision = p.PublishedRevision!.Value, p.PublishedContent })
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return playlist is null
            ? null
            : new PublishedPlaylist(id, playlist.Name, playlist.Revision, Applications.Deserialize(playlist.PublishedContent)
                .SelectMany(Content)
                .ToList());
    }

    public async Task<IReadOnlyList<PublishedContent>> DraftAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var items = await db.Items.AsNoTracking().Where(i => i.PlaylistId == id).OrderBy(i => i.Position).ToListAsync(cancellationToken).ConfigureAwait(false);
        var used = items.Select(i => Applications.CompositionOf(i.Application, i.Settings)).OfType<Guid>().Distinct().ToList();
        var compositions = await db.Library.AsNoTracking().Where(c => used.Contains(c.Id)).ToDictionaryAsync(c => c.Id, cancellationToken).ConfigureAwait(false);
        var documents = await HtmlPages.HtmlPageUses.DocumentsAsync(db, cancellationToken).ConfigureAwait(false);
        var leaving = await ApplicationSettings.LeavingAsync(db, cancellationToken).ConfigureAwait(false);
        var placeholders = await Picked.PickedFile.PlaceholdersAsync(db, cancellationToken).ConfigureAwait(false);
        return items.Where(i => !leaving.Contains(i.Application))
            .Select(i => Frozen(i, compositions, documents, leaving, placeholders)).OfType<PublishedItem>()
            .SelectMany(Content).ToList();
    }

    private static IEnumerable<PublishedContent> Content(PublishedItem item, int index)
    {
        if (Applications.ReadComposition(item.Application, item.Settings) is { } composition)
        {
            return [new PublishedContent(item.Application, item.DurationSeconds, null, ContentLook.Default)
            {
                Page = Applications.Write(composition.Doc),
                Media = composition.Doc.Media().ToList(),
            }];
        }

        if (SceneContents.SceneOf(item.Application, item.Settings) is { } scene)
        {
            return [new PublishedContent(item.Application, item.DurationSeconds, null, ContentLook.Default) { SceneId = scene }];
        }

        if (Applications.ReadRss(item.Application, item.Settings) is { } rss)
        {
            return [new PublishedContent(item.Application, rss.TotalSeconds, null, ContentLook.Default with { From = rss.From, To = rss.To })
            {
                Feed = new FeedShow(
                    rss.Address, rss.Presentation, rss.Articles, rss.SecondsPerArticle, rss.ShowImage, rss.ShowSummary, rss.ShowDate, rss.ShowSource, rss.Qr, rss.Look),
            }];
        }

        if (Applications.ReadWeather(item.Application, item.Settings) is { } weather)
        {
            return weather.Place is { } place
                ? [new PublishedContent(item.Application, item.DurationSeconds, null, ContentLook.Default with { From = weather.From, To = weather.To })
                {
                    Weather = new WeatherShow(
                        place.Name, place.Latitude, place.Longitude, weather.Presentation, weather.ShowWind, weather.ShowRain, weather.ShowHumidity,
                        weather.ShowTime, weather.Unit, weather.Look),
                }]
                : [];
        }

        if (Applications.ReadCanva(item.Application, item.Settings) is { } canva)
        {
            return Slides(canva.SlidesApplication, canva.AsSlideshow(), index);
        }

        if (Applications.ReadGoogleSlides(item.Application, item.Settings) is { } google)
        {
            return Slides(Applications.ImageSlides, google.AsSlideshow(), index);
        }

        if (Applications.ReadGoogleDocs(item.Application, item.Settings) is { } document)
        {
            // Nothing to show before its first copy is done, nor when its pages then turn out to last too long.
            return document.Pages.Count == 0 || document.TooLong ? [] : [new PublishedContent(item.Application, document.TotalSeconds, null, ContentLook.Default with { From = document.From, To = document.To })
            {
                Document = document.AsShow(),
                Media = document.Played,
            }];
        }

        if (Applications.ReadGoogleSheets(item.Application, item.Settings) is { } sheet)
        {
            return [new PublishedContent(item.Application, sheet.TotalSeconds, null, ContentLook.Default with { From = sheet.From, To = sheet.To })
            {
                Table = new TableShow(
                    sheet.FileId, sheet.Tab, sheet.Range, sheet.NameShown, sheet.Header, sheet.RowsPerPage, sheet.SecondsPerPage, sheet.ShowTime, sheet.Look),
            }];
        }

        if (Applications.ReadImmich(item.Application, item.Settings) is { } album)
        {
            return Mixed(
                album.Played.Select(i => (i.MediaId, i.Video, i.Seconds)).ToList(), album.SecondsPerPhoto,
                new ContentLook(album.Fit, ColorOf(album.BackgroundShown, album.BackgroundColor), 50, 50, ContentSettings.NoMotion, 0, null, album.Volume, album.From, album.To),
                album.Transition, album.TransitionSpeed, album.Order, index);
        }

        if (Applications.ReadGoogleDrive(item.Application, item.Settings) is { } drive)
        {
            // Out of the screens once its copies turn out to make too many pictures, or to last too long.
            return drive.TooMuch ? [] : Mixed(
                drive.Played.Select(p => (p.MediaId, p.Video, p.Seconds)).ToList(), drive.SecondsPerImage,
                new ContentLook(drive.Fit, ColorOf(drive.BackgroundShown, drive.BackgroundColor), 50, 50, ContentSettings.NoMotion, 0, null, drive.Volume, drive.From, drive.To),
                drive.Transition, drive.TransitionSpeed, drive.Order, index);
        }

        if (Applications.ReadHtmlPage(item.Application, item.Settings) is { } html)
        {
            return html.DocumentId is { } package
                ? [new PublishedContent(item.Application, item.DurationSeconds, null, ContentLook.Default with { From = html.From, To = html.To })
                {
                    Html = new HtmlShow(package, html.Reload),
                    Transition = html.Transition,
                    TransitionSpeed = html.TransitionSpeed,
                }]
                : [];
        }

        return Applications.ReadSlideshow(item.Application, item.Settings) is { } slides
            ? Slides(item.Application, slides, index)
            : [new PublishedContent(item.Application, item.DurationSeconds, Applications.MediaOf(item.Application, item.Settings), LookOf(item))];
    }

    /// <summary>
    /// One content per media of a slideshow, in order, the way an Image or a Video content of the same settings is published: each media with
    /// its own settings, or those the slideshow gives to all (applications.md, rules 40 bis and 43).
    /// </summary>
    private static IEnumerable<PublishedContent> Slides(string application, SlideshowSettings slides, int index)
    {
        var video = application == Applications.VideoSlides;
        return slides.Media.Select((media, position) =>
        {
            var background = slides.BackgroundOf(media, application);
            var color = background == ContentSettings.Color ? slides.ColorOf(media) ?? ContentSettings.Black : background;
            var (from, to) = slides.PeriodOf(media);
            var look = new ContentLook(
                slides.FitOf(media), color, media.FocusX, media.FocusY, video ? ContentSettings.NoMotion : slides.MotionOf(media, position),
                media.Start ?? 0, media.End, video ? slides.VolumeOf(media) : 0, from, to);
            return new PublishedContent(video ? PublishedContent.Video : PublishedContent.Image, slides.SecondsOf(media, application), media.MediaId, look)
            {
                Transition = slides.TransitionFor(application),
                TransitionSpeed = slides.TransitionSpeed,
                Shuffle = slides.Order == SlideshowSettings.Random && slides.Media.Count > 1 ? $"slideshow-{index}" : null,
            };
        });
    }

    /// <summary>
    /// One content per picture of an « Album Immich » or of a Google Drive content, images and videos mixed, framed as set; each image for its
    /// duration, each video whole and once (applications.md, rules 109, 110 and 130 ter).
    /// </summary>
    private static IEnumerable<PublishedContent> Mixed(
        List<(Guid MediaId, bool Video, int Seconds)> played, int secondsPerImage, ContentLook look, string transition, string speed, string order, int index) =>
        played.Select(shown => new PublishedContent(
            shown.Video ? PublishedContent.Video : PublishedContent.Image,
            shown.Video ? Math.Max(Applications.MinSeconds, shown.Seconds) : secondsPerImage,
            shown.MediaId,
            shown.Video ? look : look with { Volume = 0 })
        {
            Transition = transition,
            TransitionSpeed = speed,
            Shuffle = order == SlideshowSettings.Random && played.Count > 1 ? $"slideshow-{index}" : null,
        });

    private static string ColorOf(string background, string? color) => background == ContentSettings.Color ? color ?? ContentSettings.Black : background;

    private static ContentLook LookOf(PublishedItem item)
    {
        if (Applications.Read(item.Application, item.Settings) is not { } settings)
        {
            return ContentLook.Default;
        }

        var background = settings.BackgroundFor(item.Application);
        return new ContentLook(
            settings.Fit,
            background == ContentSettings.Color ? settings.BackgroundColor ?? ContentSettings.Black : background,
            settings.FocusX,
            settings.FocusY,
            settings.Motion,
            settings.Start ?? 0,
            settings.End,
            settings.Volume,
            settings.From,
            settings.To);
    }

    /// <summary>
    /// The draft of each playlist that changed becomes its published version; the Flux RSS contents stay out while the application is off,
    /// the Météo ones while it is not installed or off (applications.md, rules 57 and 63); the others stay as they are.
    /// The screens are already saved when this runs: a draft changed meanwhile is read again and frozen as it now is.
    /// </summary>
    public async Task PublishAsync(IReadOnlyCollection<Guid> playlistIds, CancellationToken cancellationToken = default)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await FreezeAsync(playlistIds, cancellationToken).ConfigureAwait(false);
                return;
            }
            catch (DbUpdateConcurrencyException) when (attempt < 5)
            {
                db.ChangeTracker.Clear();
            }
        }
    }

    private async Task FreezeAsync(IReadOnlyCollection<Guid> playlistIds, CancellationToken cancellationToken)
    {
        var playlists = await db.Playlists.Where(p => playlistIds.Contains(p.Id) && p.PublishedRevision != p.DraftRevision)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        if (playlists.Count == 0)
        {
            return;
        }

        var ids = playlists.Select(p => p.Id).ToList();
        var items = (await db.Items.Where(i => ids.Contains(i.PlaylistId)).OrderBy(i => i.Position).ToListAsync(cancellationToken).ConfigureAwait(false))
            .ToLookup(i => i.PlaylistId);
        var used = items.SelectMany(g => g).Select(i => Applications.CompositionOf(i.Application, i.Settings)).OfType<Guid>().Distinct().ToList();
        var compositions = await db.Library.AsNoTracking().Where(c => used.Contains(c.Id)).ToDictionaryAsync(c => c.Id, cancellationToken).ConfigureAwait(false);
        var now = clock.GetUtcNow();
        var documents = await HtmlPages.HtmlPageUses.DocumentsAsync(db, cancellationToken).ConfigureAwait(false);
        var leaving = await ApplicationSettings.LeavingAsync(db, cancellationToken).ConfigureAwait(false);
        var placeholders = await Picked.PickedFile.PlaceholdersAsync(db, cancellationToken).ConfigureAwait(false);
        foreach (var playlist in playlists)
        {
            playlist.PublishedContent = Applications.Serialize(items[playlist.Id]
                .Where(i => !leaving.Contains(i.Application))
                .Select(i => Frozen(i, compositions, documents, leaving, placeholders)).OfType<PublishedItem>().ToList());
            playlist.PublishedRevision = playlist.DraftRevision;
            playlist.PublishedAt = now;
            playlist.PublishedBy = person.Account?.Id;
            await changes.KeepMediaLinksAsync(playlist, items[playlist.Id].ToList(), cancellationToken).ConfigureAwait(false);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// A content as published: a composition with its name and page as they are now (compositions.md, rule 27), without the elements of
    /// the applications that leave the screens (applications.md, rules 57 and 63); a page with its package as it is now (rule 146); null when it is gone, or not ready yet (rule 135).
    /// </summary>
    private static PublishedItem? Frozen(
        PlaylistItem item, Dictionary<Guid, Compositions.SavedComposition> compositions, IReadOnlyDictionary<Guid, Guid> documents, IReadOnlySet<string> leaving,
        IReadOnlySet<Guid> placeholders)
    {
        if (Applications.ReadHtmlPage(item.Application, item.Settings) is { } html)
        {
            return documents.TryGetValue(html.PageId, out var document)
                ? new PublishedItem(item.Application, item.DurationSeconds, Applications.Write(html with { DocumentId = document }))
                : null;
        }

        if (Applications.CompositionOf(item.Application, item.Settings) is not { } id)
        {
            return Applications.Prepared(new PublishedItem(item.Application, item.DurationSeconds, item.Settings), placeholders);
        }

        return compositions.TryGetValue(id, out var composition)
            ? new PublishedItem(item.Application, item.DurationSeconds, Applications.Write(new Compositions.CompositionSettings
            {
                CompositionId = id,
                Name = composition.Name,
                Doc = Applications.ReadDocument(composition.Document).Without(leaving),
            }))
            : null;
    }
}
