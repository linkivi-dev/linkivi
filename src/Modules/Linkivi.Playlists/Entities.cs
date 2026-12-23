using Linkivi.Modularity;

namespace Linkivi.Playlists;

/// <summary>
/// A playlist: its draft is the rows of <see cref="PlaylistItem"/>; publishing freezes them in
/// <see cref="PublishedContent"/>, the only version screens read (spec listes.md, rules 6 and 7).
/// </summary>
internal sealed class Playlist : IOrganizationOwned
{
    public const int NameMaxLength = 60;

    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public required string Name { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public Guid CreatedBy { get; set; }

    /// <summary>The last change of the draft or of the name, for « Modifiées récemment » (rule 5).</summary>
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Raised by every change of the draft, the name included.</summary>
    public int DraftRevision { get; set; }

    /// <summary>The draft revision last published; null while never published.</summary>
    public int? PublishedRevision { get; set; }

    public DateTimeOffset? PublishedAt { get; set; }

    public Guid? PublishedBy { get; set; }

    /// <summary>The published contents, as JSON (<see cref="PublishedItem"/>).</summary>
    public string? PublishedContent { get; set; }

    /// <summary>PostgreSQL's xmin: two people changing the same playlist at once (rule 10).</summary>
    public uint Version { get; set; }

    /// <summary>
    /// The versions replaced since by nothing but copies that got ready (applications.md, rule 135): a window opened on one of them may still
    /// save. They hold while <see cref="CopiedRevision"/> is the draft revision.
    /// </summary>
    public long[] CopiedVersions { get; set; } = [];

    public int CopiedRevision { get; set; }

    /// <summary>Whether what someone read as <paramref name="version"/> was changed by nobody since.</summary>
    public bool IsAt(uint version) => Version == version || (CopiedRevision == DraftRevision && CopiedVersions.Contains(version));
}

/// <summary>A content of the draft: an application inserted with its settings (rule 1).</summary>
internal sealed class PlaylistItem : IOrganizationOwned
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid PlaylistId { get; set; }

    public int Position { get; set; }

    /// <summary>« image » in the vertical slice (<see cref="Applications"/>).</summary>
    public required string Application { get; set; }

    public int DurationSeconds { get; set; }

    /// <summary>The settings of the application, as JSON.</summary>
    public required string Settings { get; set; }
}

/// <summary>A media used by the draft or the published version of a playlist (ADR 0009), read by <see cref="PlaylistMediaUsage"/>.</summary>
internal sealed class PlaylistMediaLink : IOrganizationOwned
{
    public Guid OrganizationId { get; set; }

    public Guid PlaylistId { get; set; }

    public Guid MediaId { get; set; }
}

/// <summary>An application the organization has turned off: no longer offered in the playlists (applications.md, rule 16; ADR 0019).</summary>
internal sealed class DisabledApplication : IOrganizationOwned
{
    public Guid OrganizationId { get; set; }

    public required string Application { get; set; }
}

/// <summary>An application that is not standard, installed by the organization from the Store (applications.md, rule 17 ter; ADR 0031).</summary>
internal sealed class InstalledApplication : IOrganizationOwned
{
    public Guid OrganizationId { get; set; }

    public required string Application { get; set; }

    public DateTimeOffset InstalledAt { get; set; }
}

/// <summary>A content as published.</summary>
internal sealed record PublishedItem(string Application, int DurationSeconds, string Settings);
