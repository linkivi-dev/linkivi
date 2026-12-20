using Linkivi.Immich.Contracts;
using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>
/// A copy is done (applications.md, rules 112 to 114 and 117; ADR 0039): its items join every content of the company that waits for it, a
/// first copy or an update, and their playlists wait for « Publier »; the copies an update replaced are then deleted once nothing uses them.
/// A copy that found no album marks its contents « Album introuvable dans Immich »; another failure changes nothing (the window tells it).
/// </summary>
internal sealed class ImmichJoin(PlaylistsDbContext db, PlaylistChanges changes, IAttachedMedia attached) : IImmichCopyListener
{
    public async Task CopiedAsync(ImmichCopyView copy, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(copy);
        if (copy.State is not (ImmichCopyState.Done or ImmichCopyState.Failed))
        {
            return;
        }

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                if (await JoinAsync(copy, cancellationToken).ConfigureAwait(false) && copy.State == ImmichCopyState.Done)
                {
                    try
                    {
                        await attached.ForgetUnusedAsync(cancellationToken).ConfigureAwait(false);
                    }
                    catch (UnauthorizedAccessException)
                    {
                    }
                }

                return;
            }
            catch (DbUpdateConcurrencyException) when (attempt < 5)
            {
                db.ChangeTracker.Clear();
            }
        }
    }

    /// <summary>The settings of a content once <paramref name="copy"/> gives its items; an unticked item that left the album leaves the list.</summary>
    public static ImmichSettings Joined(ImmichSettings settings, ImmichCopyView copy)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(copy);
        var items = copy.Items.Select(i => new ImmichShownItem(i.ItemId, i.MediaId, i.Kind == ImmichItemKind.Video, i.Seconds, i.TakenAt)).ToList();
        return settings with
        {
            CopyId = copy.Id,
            UpdateId = settings.UpdateId == copy.Id ? null : settings.UpdateId,
            AlbumName = copy.AlbumName,
            AlbumChangedAt = copy.AlbumChangedAt,
            AlbumGone = false,
            Items = items,
            Unchecked = settings.Unchecked.Where(u => items.Any(i => i.ItemId == u)).ToList(),
            CopiedAt = copy.CopiedAt,
        };
    }

    /// <summary>Whether contents took the copy.</summary>
    private async Task<bool> JoinAsync(ImmichCopyView copy, CancellationToken cancellationToken)
    {
        var waiting = (await db.Items.Where(i => i.Application == Applications.Immich).ToListAsync(cancellationToken).ConfigureAwait(false))
            .Select(i => (Item: i, Settings: Applications.ReadImmich(i.Application, i.Settings)!))
            .Where(x => (x.Settings.CopyId == copy.Id && x.Settings.CopiedAt is null) || x.Settings.UpdateId == copy.Id)
            .ToList();
        if (waiting.Count == 0)
        {
            return false;
        }

        if (copy.State == ImmichCopyState.Failed)
        {
            if (copy.Problem != ImmichCopyProblem.AlbumGone)
            {
                return false;
            }

            foreach (var (item, settings) in waiting)
            {
                item.Settings = Applications.Write(settings with { AlbumGone = true });
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }

        foreach (var (item, settings) in waiting)
        {
            var joined = Joined(settings, copy);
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
