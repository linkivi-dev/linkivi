using Linkivi.Modularity;

namespace Linkivi.Media;

/// <summary>The kinds of file the library holds. Images only until videos come (spec medias.md, rule 11).</summary>
internal enum MediaKind
{
    Image,
}

/// <summary>An imported file of the organization. Its file never changes: renaming touches the name only.</summary>
internal sealed class MediaItem : IOrganizationOwned
{
    public const int NameMaxLength = 100;

    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public required string Name { get; set; }

    public MediaKind Kind { get; set; }

    /// <summary>« image/jpeg », as sent back when the file is read.</summary>
    public required string ContentType { get; set; }

    /// <summary>« .jpg », the extension of the stored file.</summary>
    public required string Extension { get; set; }

    public int Width { get; set; }

    public int Height { get; set; }

    /// <summary>Size of the stored file, in bytes.</summary>
    public long Size { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public Guid CreatedBy { get; set; }

    /// <summary>PostgreSQL's xmin: two people renaming the same media at once (« Ce média a changé »).</summary>
    public uint Version { get; set; }
}
