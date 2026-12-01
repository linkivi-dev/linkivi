namespace Linkivi.Playlists.Contracts;

/// <summary>A screen that shows a playlist, with the zone it stands in and whether it stands in portrait.</summary>
public sealed record PlaylistScreen(Guid Id, string Name, Guid ZoneId, bool IsPortrait);

/// <summary>
/// Implemented by the module that shows playlists (the screens, ADR 0009): publishing reaches these
/// screens, and a playlist they show cannot be deleted (spec listes.md, rules 7, 11, 12). None means no screen.
/// </summary>
public interface IPlaylistUsage
{
    /// <summary>The screens of the current organization that show this playlist.</summary>
    Task<IReadOnlyList<PlaylistScreen>> ScreensAsync(Guid playlistId, CancellationToken cancellationToken = default);
}
