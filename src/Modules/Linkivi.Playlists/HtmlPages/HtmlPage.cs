using Linkivi.Modularity;

namespace Linkivi.Playlists.HtmlPages;

/// <summary>A web page written or imported by the company (applications.md, rules 139 to 150): the lists show it by its id, always as last saved.</summary>
internal sealed class HtmlPage : IOrganizationOwned
{
    public const int NameMaxLength = 100;

    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public required string Name { get; set; }

    /// <summary>Its package in the storage: a new one at every save (ADR 0053).</summary>
    public Guid DocumentId { get; set; }

    /// <summary>The code and the files, in bytes: what the page takes in the storage of the offer.</summary>
    public long Size { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public Guid CreatedBy { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>PostgreSQL's xmin: a save made on an older version is refused.</summary>
    public uint Version { get; set; }
}

/// <summary>A package in the storage, kept while a page or a published list shows it (ADR 0053).</summary>
internal sealed class HtmlPageDocument : IOrganizationOwned
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>The settings of a Page HTML content, kept as JSON in the content (applications.md, rules 145 and 146).</summary>
public sealed record HtmlPageSettings
{
    public const int DefaultSeconds = 20;

    public Guid PageId { get; init; }

    /// <summary>The name in the list; the page's when none is given.</summary>
    public string? Name { get; init; }

    public string Transition { get; init; } = SlideshowSettings.Fade;

    public string TransitionSpeed { get; init; } = SlideshowSettings.NormalSpeed;

    /// <summary>The page starts again each time the content comes.</summary>
    public bool Reload { get; init; } = true;

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    /// <summary>The package of the page as it was published; null in a draft, which always shows the page as it is now.</summary>
    public Guid? DocumentId { get; init; }
}
