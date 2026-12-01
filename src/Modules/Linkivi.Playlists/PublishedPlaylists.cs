using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

internal sealed class PublishedPlaylists(PlaylistsDbContext db) : IPublishedPlaylists
{
    public async Task<IReadOnlyList<PublishedPlaylistSummary>> ListAsync(CancellationToken cancellationToken = default) =>
        await db.Playlists.Where(p => p.PublishedRevision != null)
            .OrderBy(p => p.Name).ThenBy(p => p.CreatedAt)
            .Select(p => new PublishedPlaylistSummary(p.Id, p.Name, p.PublishedRevision!.Value))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<PublishedPlaylist?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var playlist = await db.Playlists.AsNoTracking()
            .Where(p => p.Id == id && p.PublishedRevision != null)
            .Select(p => new { p.Name, Revision = p.PublishedRevision!.Value, p.PublishedContent })
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return playlist is null
            ? null
            : new PublishedPlaylist(id, playlist.Name, playlist.Revision, Applications.Deserialize(playlist.PublishedContent)
                .Select(i => new PublishedContent(i.Application, i.DurationSeconds, Applications.MediaOf(i.Application, i.Settings)))
                .ToList());
    }
}
