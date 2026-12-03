using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens;

/// <summary>
/// The screens as the playlists see them: the screens that show a playlist, or will once published, with their state
/// (listes.md, rules 11, 16 and 17).
/// </summary>
internal sealed class ScreenPlaylists(ScreensDbContext db, ScreenDirectory directory) : IPlaylistUsage
{
    public async Task<IReadOnlyList<PlaylistScreen>> ScreensAsync(Guid playlistId, CancellationToken cancellationToken = default) =>
        (await ReadAsync(s => s.PlaylistId == playlistId || s.PublishedPlaylistId == playlistId, cancellationToken).ConfigureAwait(false))
        .Select(s => s.Screen).DistinctBy(s => s.Id).ToList();

    public async Task<IReadOnlyList<PlaylistShowing>> ShowingsAsync(CancellationToken cancellationToken = default) =>
        await ReadAsync(s => s.PlaylistId != null || s.PublishedPlaylistId != null, cancellationToken).ConfigureAwait(false);

    private async Task<IReadOnlyList<PlaylistShowing>> ReadAsync(System.Linq.Expressions.Expression<Func<Screen, bool>> which, CancellationToken cancellationToken)
    {
        var screens = await db.Screens.AsNoTracking().Where(which).ToListAsync(cancellationToken).ConfigureAwait(false);
        if (screens.Count == 0)
        {
            return [];
        }

        var ids = screens.Select(s => s.Id).ToList();
        var contacts = await db.Contacts.AsNoTracking().Where(c => ids.Contains(c.ScreenId)).ToDictionaryAsync(c => c.ScreenId, cancellationToken).ConfigureAwait(false);
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        return screens.SelectMany(s =>
        {
            var state = snapshot.StateOf(s, contacts.GetValueOrDefault(s.Id)) == ScreenState.Offline ? PlaylistScreenState.Offline
                : snapshot.IsPending(s) ? PlaylistScreenState.Waiting
                : PlaylistScreenState.Online;
            var screen = new PlaylistScreen(s.Id, s.Name, snapshot.ZoneOf(s), s.Orientation == ScreenOrientation.Portrait) { State = state };
            return new[] { s.PlaylistId, s.PublishedPlaylistId }.OfType<Guid>().Distinct().Select(p => new PlaylistShowing(p, screen));
        }).ToList();
    }
}
