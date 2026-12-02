using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>A media used by a playlist, in its draft or its published version, cannot be deleted (spec medias.md, rule 9).</summary>
internal sealed class PlaylistMediaUsage(PlaylistsDbContext db) : IMediaUsage
{
    public async Task<IReadOnlyList<string>> UsedByAsync(Guid mediaId, CancellationToken cancellationToken = default) =>
        await db.MediaLinks.Where(l => l.MediaId == mediaId)
            .Join(db.Playlists, l => l.PlaylistId, p => p.Id, (_, p) => p.Name)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<Guid>> UsedAsync(CancellationToken cancellationToken = default) =>
        await db.MediaLinks.Select(l => l.MediaId).Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);
}
