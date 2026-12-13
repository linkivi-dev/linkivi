using Linkivi.Canva.Contracts;
using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>
/// An export is done (applications.md, rules 89, 92 and 93; ADR 0036 and 0037): its pages join every content of the company that waits for
/// it, a first export or an update, and their playlists wait for « Publier »; the pages an update replaced are then deleted once nothing uses
/// them, at that export or a later one. A failed export changes nothing: the window of the content tells it.
/// </summary>
internal sealed class CanvaJoin(PlaylistsDbContext db, PlaylistChanges changes, IAttachedMedia attached) : ICanvaExportListener
{
    public async Task ExportedAsync(CanvaExportView done, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(done);
        if (done.State != CanvaExportState.Done)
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

    /// <summary>The pages no content uses any more go; secondary, it never fails the export (the member who asked may have lost the right).</summary>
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

    /// <summary>The settings of a content once <paramref name="done"/> gives its pages; a page chosen that left the design leaves the choice.</summary>
    public static CanvaSettings Joined(CanvaSettings settings, CanvaExportView done)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(done);
        var chosen = settings.Chosen.Where(n => n <= done.Pages.Count).ToList();
        return settings with
        {
            ExportId = done.Id,
            UpdateId = settings.UpdateId == done.Id ? null : settings.UpdateId,
            IsVideo = done.IsVideo,
            Pages = done.Pages,
            PageCount = done.PageCount,
            VideoSeconds = done.VideoSeconds,
            ExportedAt = done.ExportedAt,
            DesignUpdatedAt = done.DesignUpdatedAt,
            AllPages = settings.AllPages || chosen.Count == 0,
            Chosen = settings.AllPages || chosen.Count == 0 ? [] : chosen,
        };
    }

    /// <summary>Whether contents took the pages, so that pages no content uses any more may go.</summary>
    private async Task<bool> JoinAsync(CanvaExportView done, CancellationToken cancellationToken)
    {
        var waiting = (await db.Items.Where(i => i.Application == Applications.Canva).ToListAsync(cancellationToken).ConfigureAwait(false))
            .Select(i => (Item: i, Settings: Applications.ReadCanva(i.Application, i.Settings)!))
            .Where(x => (x.Settings.ExportId == done.Id && x.Settings.ExportedAt is null) || x.Settings.UpdateId == done.Id)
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
