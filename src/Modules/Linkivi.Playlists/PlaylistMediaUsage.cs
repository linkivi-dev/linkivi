using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>A media used by a playlist, in its draft or its published version, cannot be deleted (spec medias.md, rule 9).</summary>
internal sealed class PlaylistMediaUsage(PlaylistsDbContext db, PlaylistChanges changes, TimeProvider clock) : IMediaUsage
{
    public async Task<IReadOnlyList<string>> UsedByAsync(Guid mediaId, CancellationToken cancellationToken = default) =>
        await db.MediaLinks.Where(l => l.MediaId == mediaId)
            .Join(db.Playlists, l => l.PlaylistId, p => p.Id, (_, p) => p.Name)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<Guid>> UsedAsync(CancellationToken cancellationToken = default) =>
        await db.MediaLinks.Select(l => l.MediaId).Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);

    /// <summary>The contents keep their settings; each playlist changed waits for « Publier » like any other change.</summary>
    public async Task ReplaceAsync(Guid replaced, Guid replacement, CancellationToken cancellationToken = default)
    {
        var ids = await db.MediaLinks.Where(l => l.MediaId == replaced).Select(l => l.PlaylistId).ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var playlist in await db.Playlists.Where(p => ids.Contains(p.Id)).ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            var items = await db.Items.Where(i => i.PlaylistId == playlist.Id).OrderBy(i => i.Position).ToListAsync(cancellationToken).ConfigureAwait(false);
            var changed = false;
            foreach (var item in items)
            {
                if (Applications.Read(item.Application, item.Settings) is { } settings && settings.MediaId == replaced)
                {
                    item.Settings = Applications.Write(settings with { MediaId = replacement });
                    changed = true;
                }
            }

            if (changed)
            {
                playlist.DraftRevision++;
                playlist.UpdatedAt = clock.GetUtcNow();
            }

            await changes.KeepMediaLinksAsync(playlist, items, cancellationToken).ConfigureAwait(false);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
