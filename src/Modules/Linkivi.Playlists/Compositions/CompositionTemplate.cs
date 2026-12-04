using Linkivi.Modularity;

namespace Linkivi.Playlists.Compositions;

/// <summary>A page saved under « Mes modèles » (compositions.md, rule 21; ADR 0022), offered to every composition of the company.</summary>
internal sealed class CompositionTemplate : IOrganizationOwned
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public required string Name { get; set; }

    /// <summary>The page, as JSON (<see cref="CompositionDocument"/>).</summary>
    public required string Document { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public Guid CreatedBy { get; set; }
}
