using Linkivi.Modularity;

namespace Linkivi.Canva;

/// <summary>
/// What Canva said of a design the last time it was asked (applications.md, rules 92 and 94; ADR 0037): when it was last changed, or that it
/// is no longer in the account. Asked again when the list showing it is opened, at most every 10 minutes.
/// </summary>
internal sealed class CheckedDesign : IOrganizationOwned
{
    public Guid OrganizationId { get; set; }

    public string DesignId { get; set; } = "";

    public DateTimeOffset? UpdatedAt { get; set; }

    public bool Gone { get; set; }

    public DateTimeOffset CheckedAt { get; set; }
}
