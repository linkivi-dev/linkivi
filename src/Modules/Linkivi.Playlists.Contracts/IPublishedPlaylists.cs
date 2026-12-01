namespace Linkivi.Playlists.Contracts;

/// <summary>A published playlist as a screen chooses it; <paramref name="Revision"/> changes with each publication.</summary>
public sealed record PublishedPlaylistSummary(Guid Id, string Name, int Revision);

/// <summary>A published content: the application, its duration and, for an image or a video, the media it shows.</summary>
public sealed record PublishedContent(string Application, int DurationSeconds, Guid? MediaId)
{
    public const string Image = "image";

    public const string Video = "video";
}

/// <summary>The published version of a playlist, the only one screens show (spec listes.md, rule 7).</summary>
public sealed record PublishedPlaylist(Guid Id, string Name, int Revision, IReadOnlyList<PublishedContent> Contents);

/// <summary>
/// The published playlists of the current organization, read by the screens. Nobody needs to be
/// signed in: a screen reads the playlist it shows.
/// </summary>
public interface IPublishedPlaylists
{
    /// <summary>The playlists published at least once, by name (rule 9).</summary>
    Task<IReadOnlyList<PublishedPlaylistSummary>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>The published version, or null when the playlist does not exist or was never published.</summary>
    Task<PublishedPlaylist?> FindAsync(Guid id, CancellationToken cancellationToken = default);
}

/// <summary>Implemented by the module that shows playlists: told after each publication, to warn the screens at once (rule 7).</summary>
public interface IPlaylistPublication
{
    Task PublishedAsync(Guid playlistId, CancellationToken cancellationToken = default);
}
