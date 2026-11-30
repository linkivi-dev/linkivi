namespace Linkivi.Organizations.Contracts;

/// <summary>
/// A new organization and the account that owns it, as given at sign-up. The language names the
/// « Default » zone.
/// </summary>
public sealed record NewOrganization(string Name, string TimeZone, Guid OwnerAccountId, string Language);

/// <summary>One organization a person belongs to.</summary>
public sealed record MembershipSummary(Guid OrganizationId, string OrganizationName, MemberRole Role);

/// <summary>What other modules may ask about organizations and their members.</summary>
public interface IOrganizationDirectory
{
    public const int NameMaxLength = 100;

    /// <summary>Creates the organization with its « Default » zone and its owner, all or nothing.</summary>
    Task<Guid> CreateWithOwnerAsync(NewOrganization organization, CancellationToken cancellationToken = default);

    /// <summary>Every organization the account belongs to, by name.</summary>
    Task<IReadOnlyList<MembershipSummary>> ListMembershipsAsync(Guid accountId, CancellationToken cancellationToken = default);
}
