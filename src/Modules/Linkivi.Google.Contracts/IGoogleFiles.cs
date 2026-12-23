namespace Linkivi.Google.Contracts;

/// <summary>Whether Google could be read: no account connected, the account to reconnect, or Google not answering.</summary>
public enum GoogleReach
{
    Ready,
    NoAccount,
    Lost,
    Down,
}

/// <summary>The Google application a file belongs to: a presentation, a spreadsheet, a document, or a file kept in Google Drive.</summary>
public enum GoogleFileKind
{
    Slides,
    Sheets,
    Docs,
    Drive,
}

/// <summary>What a file of Google Drive is (applications.md, rule 130).</summary>
public enum DriveForm
{
    Image,
    Video,
    Pdf,
}

/// <summary>A tab of a spreadsheet, by Google's stable id: it is found again once renamed.</summary>
public sealed record GoogleTab(int Id, string Name);

/// <summary>
/// A file the company chose in Google's window (applications.md, rule 122): <paramref name="Slides"/> counts every slide,
/// <paramref name="Skipped"/> those Google Slides skips; <paramref name="Width"/> and <paramref name="Height"/> give its shape only. A
/// spreadsheet has <see cref="Tabs"/> instead (rule 128); the pages of a document are known once it is copied (rule 129).
/// </summary>
public sealed record GoogleFile(string Id, string Name, int Slides, int Skipped, int Width, int Height, DateTimeOffset? UpdatedAt)
{
    public GoogleFileKind Kind { get; init; }

    /// <summary>The tabs of a spreadsheet that hold cells, in order, without the hidden ones.</summary>
    public IReadOnlyList<GoogleTab> Tabs { get; init; } = [];

    /// <summary>What a file of Google Drive is; null for the other applications.</summary>
    public DriveForm? Form { get; init; }

    /// <summary>The slides that pass unless others are chosen.</summary>
    public int Shown => Slides - Skipped;

    /// <summary>Its thumbnail, read from Google by Linkivi.</summary>
    public string Thumbnail => $"/google/files/{Uri.EscapeDataString(Id)}/thumbnail";

    /// <summary>The same, large enough for a viewer.</summary>
    public string Preview => Thumbnail + "?large=true";

    public string OpenAddress => IGoogleFiles.OpenAddress(Id, Kind);
}

/// <summary>The files chosen, the last chosen first; also given when Google cannot be read.</summary>
public sealed record GoogleFileList(GoogleReach Reach, IReadOnlyList<GoogleFile> Files);

/// <summary>What the return of Google's window kept: the ids kept, and how many files could not be read as a file of the application.</summary>
public sealed record GoogleChosen(GoogleReach Reach, IReadOnlyList<string> Kept, int Refused);

public enum GoogleCopyState
{
    Waiting,
    Running,
    Done,
    Failed,
}

/// <summary>
/// Why a copy failed: Google not answering, the account to reconnect, the file deleted or no longer shared, a file refused (too many slides),
/// or no storage left (medias.md, rule 10 ter).
/// </summary>
public enum GoogleCopyProblem
{
    None,
    Down,
    Lost,
    Gone,
    Refused,
    StorageFull,

    /// <summary>A video of Google Drive heavier or longer than the offer takes (medias.md, rule 10 bis).</summary>
    TooHeavy,
    TooLong,
}

/// <summary>
/// The copy of a presentation or of a document in the background (applications.md, rules 123 and 129): an image per slide or per page, in order,
/// kept with the content, never in the library; the pages of a document are not counted before Google gave them (0); <paramref name="Skipped"/> gives the numbers, from 1, of the slides Google Slides skips.
/// </summary>
public sealed record GoogleCopyView(
    Guid Id, string FileId, GoogleCopyState State, int SlideCount, IReadOnlyList<Guid> Slides, IReadOnlyList<int> Skipped, DateTimeOffset? CopiedAt,
    GoogleCopyProblem Problem, DateTimeOffset? FileUpdatedAt = null)
{
    /// <summary>Google's stable ids of the slides, in order: a slide chosen is found again once the presentation is reordered.</summary>
    public IReadOnlyList<string> SlideIds { get; init; } = [];

    /// <summary>The shape of each page of a document, in order; empty for a presentation.</summary>
    public IReadOnlyList<PageShape> Shapes { get; init; } = [];

    /// <summary>The length of a video of Google Drive, to the second above; 0 for the rest.</summary>
    public int Seconds { get; init; }

    public DateTimeOffset RequestedAt { get; init; }
}

/// <summary>
/// The shape of a page of a document: its height for a width of 1, and where its text and its pictures are, in shares of the page, so that its
/// white margins can be cut without touching the image; <paramref name="Blank"/> when nothing is written on it.
/// </summary>
public sealed record PageShape(double Ratio, double Left, double Top, double Right, double Bottom, bool Blank = false);

/// <summary>A file as Google gives it now: when it was last changed, or deleted or no longer shared with the account.</summary>
public sealed record GoogleFileCheck(string FileId, DateTimeOffset? UpdatedAt, bool Gone);

/// <summary>What Google says of some files, read at most every 10 minutes; the files never chosen are missing.</summary>
public sealed record GoogleFileChecks(GoogleReach Reach, IReadOnlyDictionary<string, GoogleFileCheck> Files);

/// <summary>A copy asked for: the file as Google gives it now (null when it is gone), and the copy prepared.</summary>
public sealed record GoogleCopyStart(GoogleReach Reach, GoogleFile? File, Guid CopyId);

/// <summary>The files the current organization chose in its Google account, and their copies (applications.md, rules 120 to 130; ADR 0043).</summary>
public interface IGoogleFiles
{
    /// <summary>What the page asks before it opens Google's window: owner, administrators and editors only.</summary>
    const string PickerPath = "/google/picker";

    const string CopiesPath = "/google/copies";

    /// <summary>The types of files Google's window shows for Google Drive (rule 130): images, videos and PDFs.</summary>
    const string DriveTypes = "image/jpeg,image/png,image/gif,image/webp,video/mp4,video/x-m4v,video/quicktime,video/webm,video/x-matroska,video/x-msvideo,video/avi,application/pdf";

    /// <summary>The images alone, or the videos alone, for the applications that show only those (applications.md, rule 131).</summary>
    static string DriveTypesOf(bool video) => string.Join(',', DriveTypes.Split(',').Where(type => type.StartsWith(video ? "video/" : "image/", StringComparison.Ordinal)));

    /// <summary>The types of files Google's window shows for these applications together (medias.md, rule 25).</summary>
    static string TypesOf(IEnumerable<GoogleFileKind> kinds) => string.Join(',', kinds.Select(kind => kind switch
    {
        GoogleFileKind.Sheets => "application/vnd.google-apps.spreadsheet",
        GoogleFileKind.Docs => "application/vnd.google-apps.document",
        GoogleFileKind.Drive => DriveTypes,
        _ => "application/vnd.google-apps.presentation",
    }));

    /// <summary>At most 100 slides or pages, as a slideshow.</summary>
    const int MaxSlides = 100;

    /// <summary>How long the media of a file of Google Drive wait, once copied, for a content to take them; they are deleted a little later.</summary>
    static readonly TimeSpan KeptFor = TimeSpan.FromHours(23);

    static string OpenAddress(string fileId, GoogleFileKind kind = GoogleFileKind.Slides) => kind == GoogleFileKind.Drive
        ? $"https://drive.google.com/file/d/{Uri.EscapeDataString(fileId)}/view"
        : $"https://docs.google.com/{kind switch { GoogleFileKind.Sheets => "spreadsheets", GoogleFileKind.Docs => "document", _ => "presentation" }}/d/{Uri.EscapeDataString(fileId)}/edit";

    /// <summary>The files of this kind chosen, the last one first. Every member.</summary>
    Task<GoogleFileList> ListAsync(GoogleFileKind kind, CancellationToken cancellationToken = default) => ListAsync([kind], cancellationToken);

    /// <summary>The files of these kinds chosen, the last one first (medias.md, rule 25). Every member.</summary>
    Task<GoogleFileList> ListAsync(IReadOnlyCollection<GoogleFileKind> kinds, CancellationToken cancellationToken = default);

    /// <summary>Keeps the files of this kind picked in Google's window, once Google gives them to Linkivi. Owner, administrators and editors.</summary>
    Task<GoogleChosen> KeepAsync(GoogleFileKind kind, IEnumerable<string> fileIds, CancellationToken cancellationToken = default) => KeepAsync([kind], fileIds, cancellationToken);

    Task<GoogleChosen> KeepAsync(IReadOnlyCollection<GoogleFileKind> kinds, IEnumerable<string> fileIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// « Retirer de Linkivi » (medias.md, rule 25): the file is no longer offered until it is chosen again; nothing changes in Google, nor in
    /// the contents that show it. Owner, administrators and editors.
    /// </summary>
    Task<bool> RemoveAsync(string fileId, CancellationToken cancellationToken = default);

    /// <summary>
    /// « Copier dans la médiathèque » (medias.md, rule 25), in the background: an image per slide or per page, or the image or the video itself.
    /// Null for a file never chosen or a spreadsheet. Owner, administrators and editors.
    /// </summary>
    Task<GoogleCopyStart?> CopyToLibraryAsync(string fileId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Prepares the copy of a file, as Google gives it now. Nothing runs until <see cref="StartAsync(Guid, bool, CancellationToken)"/>, so a content refused or not added
    /// costs no copy. Owner, administrators and editors.
    /// </summary>
    Task<GoogleCopyStart> CopyAsync(string fileId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Prepares the copy of several files of Google Drive, as Google last described them: nothing is asked to Google, the copy itself finds what
    /// changed. The files not chosen, or gone, are left out. Owner, administrators and editors.
    /// </summary>
    Task<IReadOnlyList<GoogleCopyStart>> CopyManyAsync(IReadOnlyCollection<string> fileIds, CancellationToken cancellationToken = default);

    /// <summary>Runs a prepared copy in the background (<paramref name="keep"/>), or drops it; <see cref="IGoogleCopyListener"/> hears when it is done.</summary>
    Task StartAsync(Guid copyId, bool keep, CancellationToken cancellationToken = default) => StartAsync([copyId], keep, cancellationToken);

    Task StartAsync(IReadOnlyCollection<Guid> copyIds, bool keep, CancellationToken cancellationToken = default);

    /// <summary>
    /// Whether these files changed or are gone since they were copied; every member. <paramref name="now"/> asks Google again, whenever they were
    /// read last.
    /// </summary>
    Task<GoogleFileChecks> CheckAsync(IEnumerable<string> fileIds, bool now = false, CancellationToken cancellationToken = default);

    /// <summary>Those of these copies that belong to the current organization.</summary>
    Task<IReadOnlyDictionary<Guid, GoogleCopyView>> FindCopiesAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default);
}

/// <summary>
/// Implemented by the module that keeps the contents (the playlists): « Mise à jour automatique » (applications.md, rule 124), every minute,
/// as the member who connected the account, while the company has it on.
/// </summary>
public interface IGoogleFollower
{
    Task FollowAsync(CancellationToken cancellationToken = default);
}

/// <summary>Implemented by the module that keeps the contents: told once a copy is done or has failed, as the member who asked for it.</summary>
public interface IGoogleCopyListener
{
    Task CopiedAsync(GoogleCopyView done, CancellationToken cancellationToken = default);
}
