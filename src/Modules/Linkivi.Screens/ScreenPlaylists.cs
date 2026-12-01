using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens;

/// <summary>
/// The screens as the playlists see them: the screens that show a playlist, or will once published
/// (listes.md, rules 11 and 16).
/// </summary>
internal sealed class ScreenPlaylists(ScreensDbContext db, ScreenDirectory directory) : IPlaylistUsage
{
    public async Task<IReadOnlyList<PlaylistScreen>> ScreensAsync(Guid playlistId, CancellationToken cancellationToken = default)
    {
        var screens = await db.Screens.AsNoTracking().Where(s => s.PlaylistId == playlistId || s.PublishedPlaylistId == playlistId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        if (screens.Count == 0)
        {
            return [];
        }

        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        return screens.Select(s => new PlaylistScreen(s.Id, s.Name, snapshot.ZoneOf(s), s.Orientation == ScreenOrientation.Portrait)).ToList();
    }
}
