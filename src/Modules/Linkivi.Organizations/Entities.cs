using Linkivi.Modularity;
using Linkivi.Organizations.Contracts;

namespace Linkivi.Organizations;

internal sealed class Organization
{
    public Guid Id { get; set; }

    public required string Name { get; set; }

    public required string TimeZone { get; set; }

    public const int ContentSecondsMin = 1;
    public const int ContentSecondsMax = 3600;

    public int DefaultContentSeconds { get; set; } = 10;

    public DateTimeOffset CreatedAt { get; set; }
}

internal sealed class Zone : IOrganizationOwned
{
    public const int NameMaxLength = 60;

    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public required string Name { get; set; }

    /// <summary>Upper-case name, for the « unique without case » rule.</summary>
    public required string NormalizedName { get; set; }

    public bool IsDefault { get; set; }
}

internal sealed class Membership : IOrganizationOwned
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid AccountId { get; set; }

    public MemberRole Role { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
