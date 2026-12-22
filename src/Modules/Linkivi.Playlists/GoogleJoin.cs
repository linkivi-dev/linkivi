using Linkivi.Google.Contracts;
using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>
/// A copy is done (applications.md, rules 123 and 124; ADR 0043): its slides join every content of the company that waits for it, a first copy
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
    public static GoogleSlidesSettings Joined(GoogleSlidesSettings settings, GoogleCopyView done)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(done);
        var chosen = settings.Chosen.Where(n => n <= done.Slides.Count).ToList();
        var all = settings.AllPages || chosen.Count == 0;
        return settings with
        {
            CopyId = done.Id,
            UpdateId = settings.UpdateId == done.Id ? null : settings.UpdateId,
            Pages = done.Slides,
            PageCount = done.SlideCount,
            Skipped = done.Skipped,
            CopiedAt = done.CopiedAt,
            FileUpdatedAt = done.FileUpdatedAt,
            AllPages = all,
            Chosen = all ? [] : chosen,
        };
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
        var waiting = (await db.Items.Where(i => i.Application == Applications.GoogleSlides).ToListAsync(cancellationToken).ConfigureAwait(false))
            .Select(i => (Item: i, Settings: Applications.ReadGoogleSlides(i.Application, i.Settings)!))
            .Where(x => (x.Settings.CopyId == done.Id && x.Settings.CopiedAt is null) || x.Settings.UpdateId == done.Id)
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
