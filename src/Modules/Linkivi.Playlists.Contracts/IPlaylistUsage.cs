namespace Linkivi.Playlists.Contracts;

/// <summary>Whether a screen that shows a playlist answers, waits for « Publier », or is offline (listes.md, rule 17).</summary>
public enum PlaylistScreenState
{
    Online,
    Waiting,
    Offline,
}

/// <summary>A screen that shows a playlist, with the zone it stands in and whether it stands in portrait.</summary>
public sealed record PlaylistScreen(Guid Id, string Name, Guid ZoneId, bool IsPortrait)
{
    public PlaylistScreenState State { get; init; }
}

/// <summary>A screen and a playlist it shows, now or once published.</summary>
public sealed record PlaylistShowing(Guid PlaylistId, PlaylistScreen Screen);

/// <summary>
/// Implemented by the module that shows playlists (the screens, ADR 0009): publishing reaches these
/// screens, and a playlist they show cannot be deleted (spec listes.md, rules 7, 11, 12). None means no screen.
/// </summary>
public interface IPlaylistUsage
{
    /// <summary>The screens of the current organization that show this playlist.</summary>
    Task<IReadOnlyList<PlaylistScreen>> ScreensAsync(Guid playlistId, CancellationToken cancellationToken = default);

    /// <summary>Every screen of the current organization that shows a playlist, once per playlist it shows (listes.md, rule 17).</summary>
    Task<IReadOnlyList<PlaylistShowing>> ShowingsAsync(CancellationToken cancellationToken = default);
}
