using Linkivi.Google.Contracts;
using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>
/// A copy is done (applications.md, rules 123, 124 and 129; ADR 0043): its slides or its pages join every content of the company that waits for it, a first copy
/// or an update, and their playlists wait for « Publier »; the slides an update replaced are then deleted once nothing uses them. A failed copy
/// changes nothing: the window of the content tells it.
/// </summary>
internal sealed class GoogleJoin(PlaylistsDbContext db, PlaylistChanges changes, IAttachedMedia attached) : IGoogleCopyListener
{
    public async Task CopiedAsync(GoogleCopyView done, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(done);
        if (done.State != GoogleCopyState.Done)
        {
            return;
        }

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                if (await JoinAsync(done, cancellationToken).ConfigureAwait(false))
                {
                    await TidyAsync(cancellationToken).ConfigureAwait(false);
                }

                return;
            }
            catch (DbUpdateConcurrencyException) when (attempt < 5)
            {
                db.ChangeTracker.Clear();
            }
        }
    }

    /// <summary>The settings of a content once <paramref name="done"/> gives its slides; a slide chosen that left the presentation leaves the choice.</summary>
    public static GooglePagesSettings Joined(GooglePagesSettings settings, GoogleCopyView done)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(done);
        settings = settings with
        {
            CopyId = done.Id,
            UpdateId = settings.UpdateId == done.Id ? null : settings.UpdateId,
            Pages = done.Slides,
            PageCount = done.SlideCount,
            CopiedAt = done.CopiedAt,
            FileUpdatedAt = done.FileUpdatedAt,
        };
        return settings switch
        {
            GoogleSlidesSettings slides => Joined(slides, done),
            GoogleDocsSettings document when done.Shapes is [var first, ..] => document with { Shapes = done.Shapes, Width = 1000, Height = (int)Math.Round(1000 * first.Ratio) },
            _ => settings,
        };
    }

    private static GoogleSlidesSettings Joined(GoogleSlidesSettings settings, GoogleCopyView done)
    {
        var chosen = settings.Chosen.Select(n => NumberIn(done, settings, n)).OfType<int>().Order().ToList();
        var all = settings.AllPages || chosen.Count == 0;
        return settings with
        {
            SlideIds = done.SlideIds,
            Skipped = done.Skipped,
            AllPages = all,
            Chosen = all ? [] : chosen,
        };
    }

    /// <summary>Where the slide <paramref name="number"/> of the content is in the new copy, found by Google's id; null when it left the presentation.</summary>
    private static int? NumberIn(GoogleCopyView done, GoogleSlidesSettings settings, int number)
    {
        if (settings.SlideIds.Count == 0 || done.SlideIds.Count == 0)
        {
            return number <= done.Slides.Count ? number : null;
        }

        return number <= settings.SlideIds.Count && done.SlideIds.ToList().IndexOf(settings.SlideIds[number - 1]) is >= 0 and var index ? index + 1 : null;
    }

    /// <summary>
    /// Whether an update can take the place of the slides shown: no slide left to pass, or over 60 minutes, and the version before keeps
    /// playing (rule 122); the row then says why.
    /// </summary>
    public static GoogleAddOutcome? Unfit(GooglePagesSettings settings, GoogleCopyView done)
    {
        var joined = Joined(settings, done);
        return joined.PlayedCount == 0 ? GoogleAddOutcome.NoSlide : joined.TotalSeconds > Applications.MaxSeconds ? GoogleAddOutcome.TooLong : null;
    }

    /// <summary>The slides no content uses any more go; secondary, it never fails the copy (the member who asked may have lost the right).</summary>
    private async Task TidyAsync(CancellationToken cancellationToken)
    {
        try
        {
            await attached.ForgetUnusedAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    /// <summary>Whether contents took the slides, so that slides no content uses any more may go.</summary>
    private async Task<bool> JoinAsync(GoogleCopyView done, CancellationToken cancellationToken)
    {
        // The lists first: a window saved while the contents are read is then a conflict, never written over.
        await db.Playlists.Where(p => db.Items.Any(i => i.PlaylistId == p.Id && (i.Application == Applications.GoogleSlides || i.Application == Applications.GoogleDocs)))
            .LoadAsync(cancellationToken).ConfigureAwait(false);
        var waiting = (await db.Items.Where(i => i.Application == Applications.GoogleSlides || i.Application == Applications.GoogleDocs).ToListAsync(cancellationToken).ConfigureAwait(false))
            .Select(i => (Item: i, Settings: Applications.ReadGooglePages(i.Application, i.Settings)!))
            .Where(x => (x.Settings.CopyId == done.Id && x.Settings.CopiedAt is null) || (x.Settings.UpdateId == done.Id && Unfit(x.Settings, done) is null))
            .ToList();
        if (waiting.Count == 0)
        {
            return false;
        }

        foreach (var (item, settings) in waiting)
        {
            var joined = Joined(settings, done);
            item.Settings = Applications.Write(joined);
            item.DurationSeconds = joined.TotalSeconds;
        }

        var ids = waiting.Select(x => x.Item.PlaylistId).Distinct().ToList();
        foreach (var playlist in await db.Playlists.Where(p => ids.Contains(p.Id)).ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            playlist.DraftRevision++;
            var items = await db.Items.Where(i => i.PlaylistId == playlist.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
            await changes.KeepMediaLinksAsync(playlist, items, cancellationToken).ConfigureAwait(false);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }
}
