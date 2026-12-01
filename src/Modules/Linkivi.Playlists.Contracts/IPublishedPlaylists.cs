namespace Linkivi.Playlists.Contracts;

/// <summary>
/// A playlist as a screen chooses it: <paramref name="Revision"/> is its published revision, null while it was never
/// published; <paramref name="ToPublish"/> says its contents changed since (spec listes.md, rule 6; ecrans.md, rule 17).
/// </summary>
public sealed record PlaylistSummary(Guid Id, string Name, int? Revision, bool ToPublish);

/// <summary>A published content: the application, its duration and, for an image or a video, the media it shows.</summary>
public sealed record PublishedContent(string Application, int DurationSeconds, Guid? MediaId)
{
    public const string Image = "image";

    public const string Video = "video";
}

/// <summary>The published version of a playlist, the only one screens show (spec listes.md, rule 7).</summary>
public sealed record PublishedPlaylist(Guid Id, string Name, int Revision, IReadOnlyList<PublishedContent> Contents);

/// <summary>
/// The playlists of the current organization, read by the screens. Nobody needs to be signed in: a
/// screen reads the playlist it shows.
/// </summary>
public interface IPublishedPlaylists
{
    /// <summary>Every playlist, by name, published or not (rule 9).</summary>
    Task<IReadOnlyList<PlaylistSummary>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>The published version, or null when the playlist does not exist or was never published.</summary>
    Task<PublishedPlaylist?> FindAsync(Guid id, CancellationToken cancellationToken = default);
}

/// <summary>Publishing, done only from the Screens page (spec ecrans.md, rule 17): freezes the contents of these playlists, empty ones too.</summary>
public interface IPlaylistPublisher
{
    Task PublishAsync(IReadOnlyCollection<Guid> playlistIds, CancellationToken cancellationToken = default);
}
