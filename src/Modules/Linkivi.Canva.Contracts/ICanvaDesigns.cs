namespace Linkivi.Canva.Contracts;

/// <summary>What a design becomes on the screens (applications.md, rule 89): images for a presentation or another design, a video for a video design.</summary>
public enum CanvaDesignKind
{
    Presentation,
    Video,
    Other,
}

/// <summary>
/// A design of the company's Canva account, as the add window shows it (applications.md, rule 88): <paramref name="Width"/> and
/// <paramref name="Height"/> give its shape only; <paramref name="Thumbnail"/> is a short-lived address given by Canva; <paramref name="UpdatedAt"/>
/// is when it was last changed in Canva (applications.md, rule 92); <paramref name="EditUrl"/> opens it in Canva (medias.md, rule 21).
/// </summary>
public sealed record CanvaDesign(
    string Id, string Title, CanvaDesignKind Kind, int Pages, int Width, int Height, string? Thumbnail, DateTimeOffset? UpdatedAt = null, string? EditUrl = null);

/// <summary>One design, as Canva gives it now (medias.md, rule 19); null when it is no longer in the account or Canva could not be read.</summary>
public sealed record CanvaDesignFound(CanvaReach Reach, CanvaDesign? Design);

/// <summary>Whether Canva could be read: no account connected, the account to reconnect, or Canva not answering (applications.md, rule 88).</summary>
public enum CanvaReach
{
    Ready,
    NoAccount,
    Lost,
    Down,
}

/// <summary>A folder of the Canva projects of the account (applications.md, rule 100).</summary>
public sealed record CanvaFolder(string Id, string Name);

/// <summary>The designs of the account, the most recently changed first; empty unless <see cref="Reach"/> is ready.</summary>
public sealed record CanvaDesignList(CanvaReach Reach, IReadOnlyList<CanvaDesign> Designs)
{
    /// <summary>Shown by folder (rule 100): <see cref="Folders"/> of the open folder, then its designs; otherwise every design.</summary>
    public bool ByFolder { get; init; }

    /// <summary>The folders of the open folder, the most recently changed first.</summary>
    public IReadOnlyList<CanvaFolder> Folders { get; init; } = [];

    /// <summary>The folders from the top of the projects to the open one; empty at the top.</summary>
    public IReadOnlyList<CanvaFolder> Path { get; init; } = [];

    /// <summary>The account was connected before Linkivi read the folders: to reconnect once to see them.</summary>
    public bool FoldersToReconnect { get; init; }
}

public enum CanvaExportState
{
    Waiting,
    Running,
    Done,
    Failed,
}

/// <summary>Why an export failed: Canva not answering, the account to reconnect, the design no longer in the account, or Canva refusing it.</summary>
public enum CanvaExportProblem
{
    None,
    Down,
    Lost,
    Gone,
    Refused,

    /// <summary>Over the weight or the length of a video of the offer, or no storage left (medias.md, rules 10 to 10 ter).</summary>
    TooHeavy,
    TooLong,
    StorageFull,
}

/// <summary>
/// The export of a design in the background (applications.md, rules 89 and 93): its <paramref name="Pages"/> are media kept with the content,
/// never in the library, in Canva's order; a video design gives one, of <paramref name="VideoSeconds"/>. <paramref name="DesignUpdatedAt"/> is
/// when the design exported was last changed in Canva.
/// </summary>
public sealed record CanvaExportView(
    Guid Id, string DesignId, CanvaExportState State, int PagesDone, int PageCount, IReadOnlyList<Guid> Pages, bool IsVideo, int VideoSeconds,
    DateTimeOffset? ExportedAt, CanvaExportProblem Problem, DateTimeOffset? DesignUpdatedAt = null);

/// <summary>A design as Canva gives it now (applications.md, rules 92 and 94): when it was last changed, or no longer in the account.</summary>
public sealed record CanvaDesignCheck(string DesignId, DateTimeOffset? UpdatedAt, bool Gone);

/// <summary>
/// What Canva says of some designs, read at most every 10 minutes: <see cref="Reach"/> tells whether the account can be read; the designs
/// never read are missing.
/// </summary>
public sealed record CanvaDesignChecks(CanvaReach Reach, IReadOnlyDictionary<string, CanvaDesignCheck> Designs);

/// <summary>An export asked for: the design as Canva gives it now (null when it is no longer in the account), and the export that started.</summary>
public sealed record CanvaExportStart(CanvaReach Reach, CanvaDesign? Design, Guid ExportId);

/// <summary>The designs of the current organization's Canva account, and their exports (applications.md, rules 88 to 93; ADR 0036).</summary>
public interface ICanvaDesigns
{
    /// <summary>The designs whose title holds <paramref name="search"/>, at most <see cref="MaxDesigns"/>. Every member (medias.md, rule 23).</summary>
    Task<CanvaDesignList> ListAsync(string? search, CancellationToken cancellationToken = default);

    /// <summary>
    /// The folders and designs of a folder of the Canva projects (rule 100): <paramref name="path"/> gives the ids from the top, « / » between
    /// them; empty for the top, null for the folder the member had open last time, which is kept for the next time. Every design, as
    /// <see cref="ListAsync"/> gives them, while the account cannot read the folders. Every member (medias.md, rule 23).
    /// </summary>
    Task<CanvaDesignList> BrowseAsync(string? path, CancellationToken cancellationToken = default);

    /// <summary>One design, for its viewer in the page Médias (medias.md, rule 19). Every member.</summary>
    Task<CanvaDesignFound> FindAsync(string designId, CancellationToken cancellationToken = default);

    /// <summary>
    /// « Copier dans la médiathèque » (medias.md, rule 22): exports the design in the background, an image per page (a video for a design Canva
    /// gives as a video), into the library as an import; the copy no longer follows Canva. Owner, administrators and editors, Canva installed and on.
    /// </summary>
    Task<CanvaExportStart> CopyAsync(string designId, CancellationToken cancellationToken = default);

    /// <summary>Why the last « Copier dans la médiathèque » of a design failed; none when it did not.</summary>
    Task<CanvaExportProblem> LastCopyAsync(string designId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Prepares the export of a design, as Canva gives it now: one video of every page when <paramref name="animated"/> (rule 99), otherwise an
    /// image per page. Nothing runs until <see cref="StartAsync"/>, so a content refused or not added costs no export. Owner, administrators and editors.
    /// </summary>
    Task<CanvaExportStart> ExportAsync(string designId, bool animated, CancellationToken cancellationToken = default);

    /// <summary>Runs a prepared export in the background (<paramref name="keep"/>), or drops it; <see cref="ICanvaExportListener"/> hears when it is done.</summary>
    Task StartAsync(Guid exportId, bool keep, CancellationToken cancellationToken = default);

    /// <summary>Whether these designs changed or left the account since they were exported (rules 92 and 94); every member.</summary>
    Task<CanvaDesignChecks> CheckAsync(IEnumerable<string> designIds, CancellationToken cancellationToken = default);

    /// <summary>Those of these exports that belong to the current organization.</summary>
    Task<IReadOnlyDictionary<Guid, CanvaExportView>> FindExportsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default);

    const int MaxDesigns = 100;

    /// <summary>Whether a design is exported as a video: chosen « Animé » (rule 99), or a design Canva gives as a video.</summary>
    static bool AsVideo(CanvaDesign design, bool animated) => animated || design is { Kind: CanvaDesignKind.Video };

    /// <summary>At most 100 pages, or a video of 60 minutes at most (applications.md, rule 90).</summary>
    const int MaxPages = 100;

    const int MaxVideoSeconds = 60 * 60;
}

/// <summary>
/// Implemented by the module that keeps the contents (the playlists): « Mise à jour automatique » (applications.md, rule 101), every minute,
/// as the member who connected the account, while the company has it on: the contents whose design changed in Canva are exported again.
/// </summary>
public interface ICanvaFollower
{
    Task FollowAsync(CancellationToken cancellationToken = default);
}

/// <summary>Implemented by the module that keeps the contents (the playlists): told once an export is done or has failed, as the member who asked for it.</summary>
public interface ICanvaExportListener
{
    Task ExportedAsync(CanvaExportView done, CancellationToken cancellationToken = default);
}
