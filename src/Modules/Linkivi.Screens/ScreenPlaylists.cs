using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens;

/// <summary>
/// The screens as the playlists see them: which screens show a playlist (listes.md, rules 11 and 12),
/// and the devices to warn when it is published (rule 7).
/// </summary>
internal sealed class ScreenPlaylists(ScreensDbContext db, ScreenDirectory directory, ScreenSignals signals) : IPlaylistUsage, IPlaylistPublication
{
    public async Task<IReadOnlyList<PlaylistScreen>> ScreensAsync(Guid playlistId, CancellationToken cancellationToken = default)
    {
        var screens = await ShowingAsync(playlistId, cancellationToken).ConfigureAwait(false);
        if (screens.Count == 0)
        {
            return [];
        }

        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        return screens.Select(s => new PlaylistScreen(s.Id, s.Name, snapshot.ZoneOf(s), s.Orientation == ScreenOrientation.Portrait)).ToList();
    }

    public async Task PublishedAsync(Guid playlistId, CancellationToken cancellationToken = default)
    {
        var screens = await ShowingAsync(playlistId, cancellationToken).ConfigureAwait(false);
        if (screens.Count == 0)
        {
            return;
        }

        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        foreach (var screen in screens)
        {
            signals.Notify(screen.Id, snapshot.RevisionOf(screen));
        }
    }

    private Task<List<Screen>> ShowingAsync(Guid playlistId, CancellationToken cancellationToken) =>
        db.Screens.AsNoTracking().Where(s => s.PlaylistId == playlistId).ToListAsync(cancellationToken);
}
