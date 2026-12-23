namespace Linkivi.Organizations.Contracts;

/// <summary>
/// A new organization and the account that owns it, as given at sign-up. The language names the
/// « Default » zone.
/// </summary>
public sealed record NewOrganization(string Name, string TimeZone, Guid OwnerAccountId, string Language);

/// <summary>
/// The organization a person belongs to (an account has one at most, ADR 0015), with their access: deactivated or not (rule 17), and the
/// zones they see (rule 11). <paramref name="ZoneIds"/> is empty when they see the whole organization. <paramref name="ReadOnly"/>: the
/// organization is suspended, nothing can be changed (facturation.md, rule 4; ADR 0033).
/// </summary>
public sealed record MembershipSummary(
    Guid OrganizationId, string OrganizationName, MemberRole Role, bool IsActive = true, bool AllZones = true, IReadOnlyList<Guid>? ZoneIds = null,
    bool ReadOnly = false)
{
    /// <summary>Whether the person may change anything: an owner, an administrator or an editor of an organization that is not suspended.</summary>
    public bool CanEdit => !ReadOnly && Role is MemberRole.Owner or MemberRole.Admin or MemberRole.Editor;

    /// <summary>Whether the person may manage the organization: its owner or an administrator, when it is not suspended.</summary>
    public bool CanManage => !ReadOnly && Role.ManagesOrganization();
}

/// <summary>
/// The current organization as other modules need it: its time zone (IANA name), default content duration and the code of the
/// screens' hidden settings (organisations.md, rule 4 bis).
/// </summary>
public sealed record OrganizationProfile(Guid Id, string Name, string TimeZone, int DefaultContentSeconds, string? ScreenSettingsCode = null)
{
    /// <summary>The language of the screens, « fr » or « en » (organisations.md, rule 4 ter; players.md, rule 13).</summary>
    public string Language { get; init; } = "fr";
}

/// <summary>
/// A zone of the current organization (spec organisations.md, rules 19 to 21 bis); <paramref name="SyncScreens"/>: its screens
/// play their loop in step (players.md, rule 28).
/// </summary>
public sealed record ZoneSummary(Guid Id, string Name, bool IsDefault, bool SyncScreens = false);

/// <summary>What other modules may ask about organizations and their members.</summary>
public interface IOrganizationDirectory
{
    public const int NameMaxLength = 100;

    /// <summary>Creates the organization with its « Default » zone and its owner, all or nothing.</summary>
    Task<Guid> CreateWithOwnerAsync(NewOrganization organization, CancellationToken cancellationToken = default);

    /// <summary>The organization the account belongs to, even deactivated; null when it belongs to none.</summary>
    Task<MembershipSummary?> MembershipAsync(Guid accountId, CancellationToken cancellationToken = default);

    /// <summary>The account of the organization's owner (organisations.md, rule 3), whatever the current organization.</summary>
    Task<Guid?> OwnerAsync(Guid organizationId, CancellationToken cancellationToken = default);

    /// <summary>The names of these organizations, whatever the current one, for the platform's console; an erased one is left out.</summary>
    Task<IReadOnlyDictionary<Guid, string>> NamesAsync(IReadOnlyCollection<Guid> organizationIds, CancellationToken cancellationToken = default);

    /// <summary>The organization the request works in; null when none is current.</summary>
    Task<OrganizationProfile?> CurrentAsync(CancellationToken cancellationToken = default);

    /// <summary>The zones of the current organization: « Default » first, then the others by name.</summary>
    Task<IReadOnlyList<ZoneSummary>> ZonesAsync(CancellationToken cancellationToken = default);

    /// <summary>How many active members see zone <paramref name="left"/> but not zone <paramref name="joined"/>: a screen moved there leaves their sight.</summary>
    Task<int> LosingAsync(Guid left, Guid joined, CancellationToken cancellationToken = default);
}
