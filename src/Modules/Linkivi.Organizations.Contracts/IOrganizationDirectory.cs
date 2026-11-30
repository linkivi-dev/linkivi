namespace Linkivi.Organizations.Contracts;

/// <summary>
/// A new organization and the account that owns it, as given at sign-up. The language names the
/// « Default » zone.
/// </summary>
public sealed record NewOrganization(string Name, string TimeZone, Guid OwnerAccountId, string Language);

/// <summary>
/// One organization a person belongs to, with their access: deactivated or not (rule 17), and the
/// zones they see (rule 11). <paramref name="ZoneIds"/> is empty when they see the whole organization.
/// </summary>
public sealed record MembershipSummary(
    Guid OrganizationId, string OrganizationName, MemberRole Role, bool IsActive = true, bool AllZones = true, IReadOnlyList<Guid>? ZoneIds = null);

/// <summary>The current organization as other modules need it: its time zone (IANA name) and default content duration.</summary>
public sealed record OrganizationProfile(Guid Id, string Name, string TimeZone, int DefaultContentSeconds);

/// <summary>What other modules may ask about organizations and their members.</summary>
public interface IOrganizationDirectory
{
    public const int NameMaxLength = 100;

    /// <summary>Creates the organization with its « Default » zone and its owner, all or nothing.</summary>
    Task<Guid> CreateWithOwnerAsync(NewOrganization organization, CancellationToken cancellationToken = default);

    /// <summary>Every organization the account belongs to, by name, deactivated ones included.</summary>
    Task<IReadOnlyList<MembershipSummary>> ListMembershipsAsync(Guid accountId, CancellationToken cancellationToken = default);

    /// <summary>The organization the request works in; null when none is current.</summary>
    Task<OrganizationProfile?> CurrentAsync(CancellationToken cancellationToken = default);
}
