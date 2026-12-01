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

/// <summary>An imported file of the organization. Its file never changes: renaming touches the name only.</summary>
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

    /// <summary>PostgreSQL's xmin: two people renaming the same media at once (« Ce média a changé »).</summary>
    public uint Version { get; set; }
}
