using Linkivi.Modularity;

namespace Linkivi.Media;

/// <summary>The kinds of file the library holds (spec medias.md, rules 2 and 11).</summary>
public enum MediaKind
{
    Image,
    Video,
}

/// <summary>A video is converted in the background (rule 11): usable only once ready.</summary>
public enum MediaState
{
    Ready,
    Converting,
    Failed,
}

/// <summary>Why a video failed, for the console (administration.md, rule 30).</summary>
internal enum VideoFailure
{
    /// <summary>ffmpeg could not convert it.</summary>
    Broken,

    /// <summary>It no longer moved.</summary>
    Stuck,

    /// <summary>« Annuler » in the console.</summary>
    Cancelled,

    /// <summary>The server restarted and its file was gone.</summary>
    Interrupted,
}

/// <summary>
/// An imported file of the organization. Its file never changes: renaming touches the name only, and a
/// retouch makes a new media that takes the place of this one (spec medias.md, rule 14).
/// </summary>
internal sealed class MediaItem : IOrganizationOwned
{
    public const int NameMaxLength = 100;

    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public required string Name { get; set; }

    public MediaKind Kind { get; set; }

    public MediaState State { get; set; }

    /// <summary>Percent of the conversion done, while <see cref="State"/> is converting.</summary>
    public int Progress { get; set; }

    /// <summary>Why and when the conversion failed; null for a video that did not, or that failed before 2026-12-23.</summary>
    public VideoFailure? Failure { get; set; }

    public DateTimeOffset? FailedAt { get; set; }

    /// <summary>« image/jpeg », as sent back when the file is read.</summary>
    public required string ContentType { get; set; }

    /// <summary>« .jpg », the extension of the stored file.</summary>
    public required string Extension { get; set; }

    public int Width { get; set; }

    public int Height { get; set; }

    /// <summary>Size of the stored file, in bytes.</summary>
    public long Size { get; set; }

    /// <summary>Length of a video, in seconds.</summary>
    public double? Duration { get; set; }

    /// <summary>A video with a sound track (kept, played muted on the screens).</summary>
    public bool HasSound { get; set; }

    /// <summary>« MOV », the format of the file the person sent, for a video.</summary>
    public string? SourceFormat { get; set; }

    /// <summary>Size of the file the person sent, for a video; it is not kept (decision 8).</summary>
    public long? SourceSize { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public Guid CreatedBy { get; set; }

    /// <summary>The media first imported, for a retouched image: « Revenir à l'original » shows it again.</summary>
    public Guid? OriginalId { get; set; }

    /// <summary>
    /// The retouched media that took this one's place: hidden from the library, kept for the published
    /// playlists that still show it and, for an original, to come back to it.
    /// </summary>
    public Guid? ReplacedById { get; set; }

    /// <summary>Kept with a content of another module, such as a page of a Canva design (ADR 0036): never shown in the library.</summary>
    public bool Attached { get; set; }

    /// <summary>PostgreSQL's xmin: two people renaming the same media at once (« Ce média a changé »).</summary>
    public uint Version { get; set; }
}
