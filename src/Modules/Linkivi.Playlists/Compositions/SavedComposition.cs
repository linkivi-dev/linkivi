using Linkivi.Modularity;

namespace Linkivi.Playlists.Compositions;

/// <summary>
/// A composition of the library (compositions.md, rules 1 to 1 septies; ADR 0022, amendment): the lists use it by its id, and
/// changing it changes it in all of them.
/// </summary>
internal sealed class SavedComposition : IOrganizationOwned
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public required string Name { get; set; }

    /// <summary>The page, as JSON (<see cref="CompositionDocument"/>).</summary>
    public required string Document { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public Guid CreatedBy { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>PostgreSQL's xmin: a save made on an older version is refused (rule 20).</summary>
    public uint Version { get; set; }
}
