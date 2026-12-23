using Linkivi.Media.Contracts;

namespace Linkivi.Immich.Contracts;

/// <summary>
/// The copies of an album for a content « Album Immich » (applications.md, rules 109 to 114; ADR 0039): done in the background as the member
/// who asked, the files kept with the content, out of the library. An item already copied and still in the album is kept, not copied again.
/// </summary>
public interface IImmichCopies
{
    /// <summary>Where the page follows a copy: its state, the items done and their number.</summary>
    public const string ProgressPath = "/immich/copies";

    /// <summary>The most items a content shows (rule 109).</summary>
    const int MaxItems = 100;

    /// <summary>
    /// Starts copying the <paramref name="count"/> most recent items of an album (<see cref="MaxItems"/> for « Tout l'album »), reusing
    /// <paramref name="kept"/>; the album as it is, or why nothing starts (editors and above).
    /// </summary>
    Task<ImmichCopyStart> StartAsync(string albumId, int count, IReadOnlyList<ImmichCopiedItem> kept, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, ImmichCopyView>> FindAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default);

    /// <summary>
    /// The album as Immich gives it now, read at most every 10 minutes for the same album (rule 117); null when it was read sooner, or the
    /// server is not ready.
    /// </summary>
    Task<ImmichAlbumCheck?> CheckAsync(string albumId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Starts copying single items for contents of the base applications (applications.md, rule 134), out of the library; the copy of each item,
    /// the one already running when there is one (editors and above). An item Immich no longer has fails with its copy.
    /// </summary>
    Task<ImmichKeepStart> KeepAsync(IReadOnlyCollection<ImmichKeepItem> kept, CancellationToken cancellationToken = default);

    /// <summary>Those of the copies of single items that belong to the current organization.</summary>
    Task<IReadOnlyDictionary<Guid, ImmichKeptItem>> FindKeptAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default);

    /// <summary>One item as Immich gives it now; null when Immich no longer has it.</summary>
    Task<(ImmichReach Reach, ImmichItem? Item)> ItemAsync(string itemId, CancellationToken cancellationToken = default);
}

/// <summary>Told by the Immich module once a copy is done or failed, in the scope of the member who asked (the playlists listen).</summary>
public interface IImmichCopyListener
{
    Task CopiedAsync(ImmichCopyView copy, CancellationToken cancellationToken = default);
}

/// <summary>Called by the Immich module for « Mise à jour automatique » (rule 117), in the scope of the member who connected the server.</summary>
public interface IImmichFollower
{
    Task FollowAsync(CancellationToken cancellationToken = default);
}

public enum ImmichCopyState
{
    Waiting,
    Running,
    Done,
    Failed,
}

public enum ImmichCopyProblem
{
    None,

    /// <summary>The server did not answer: « Réessayer ».</summary>
    Unreachable,

    /// <summary>The key was refused: « Serveur Immich à reconnecter ».</summary>
    Lost,

    /// <summary>« Album introuvable dans Immich » (rule 114).</summary>
    AlbumGone,

    /// <summary>Over 60 minutes, no right, or Immich turned off.</summary>
    Refused,
}

/// <summary>A photo or a video copied: the media kept with the content, and the length of a video in seconds.</summary>
public sealed record ImmichCopiedItem(string ItemId, Guid MediaId, ImmichItemKind Kind, int Seconds, DateTime TakenAt);

public sealed record ImmichCopyView(
    Guid Id, string AlbumId, string AlbumName, ImmichCopyState State, int Done, int Total, IReadOnlyList<ImmichCopiedItem> Items,
    DateTimeOffset? CopiedAt, DateTimeOffset AlbumChangedAt, ImmichCopyProblem Problem)
{
    /// <summary>The items a limit of the offer refused (medias.md, rules 10 to 10 ter); the others were copied.</summary>
    public IReadOnlyList<ImportedFile> Refused { get; init; } = [];
}

/// <summary>An item to copy, as it was read when it was chosen.</summary>
public sealed record ImmichKeepItem(string ItemId, string Name, bool Video);

/// <summary>The copies of single items started, by item.</summary>
public sealed record ImmichKeepStart(ImmichReach Reach, IReadOnlyDictionary<string, Guid> Copies);

/// <summary>The copy of a single item: its media once done, or why it failed; <paramref name="Percent"/> while the file comes.</summary>
public sealed record ImmichKeptItem(Guid Id, ImmichCopyState State, Guid? MediaId, LibraryCopyProblem Problem, int? Percent);

/// <summary>A copy started (<see cref="Id"/>), or the reach or the problem that kept it from starting.</summary>
public sealed record ImmichCopyStart(ImmichReach Reach, Guid? Id, ImmichAlbum? Album, ImmichCopyProblem Problem = ImmichCopyProblem.None);

/// <summary>An album as Immich gives it, or <see cref="Gone"/>.</summary>
public sealed record ImmichAlbumCheck(ImmichAlbum? Album)
{
    public bool Gone => Album is null;
}
