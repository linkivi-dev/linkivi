using System.Globalization;
using Linkivi.Organizations.Contracts;
using Linkivi.Ui;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Linkivi.Organizations;

internal sealed class OrganizationDirectory(
    OrganizationsDbContext db, IStringLocalizer<OrganizationDirectory> localizer, TimeProvider clock, NewAccountPlan newPlan) : IOrganizationDirectory
{
    public async Task<Guid> CreateWithOwnerAsync(NewOrganization organization, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(organization);
        var name = organization.Name.Trim();
        if (name.Length is 0 or > IOrganizationDirectory.NameMaxLength)
        {
            throw new ArgumentException("The organization name is empty or too long.", nameof(organization));
        }

        var now = clock.GetUtcNow();
        var created = Add(name, organization.TimeZone, organization.Language, newPlan.Plan, now.AddDays(OfferStatus.FreeDays), now);
        db.Memberships.Add(new Membership
        {
            Id = Guid.CreateVersion7(),
            OrganizationId = created.Id,
            AccountId = organization.OwnerAccountId,
            Role = MemberRole.Owner,
            CreatedAt = now,
        });
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return created.Id;
    }

    public async Task<MembershipSummary?> MembershipAsync(Guid accountId, CancellationToken cancellationToken = default) =>
        await db.Memberships.IgnoreQueryFilters()
            .Where(m => m.AccountId == accountId)
            .Join(db.Organizations.IgnoreQueryFilters(), m => m.OrganizationId, o => o.Id, (m, o) => new { o.Id, o.Name, m.Role, m.IsActive, m.AllZones, m.ZoneIds, o.Suspension })
            .Select(m => new MembershipSummary(m.Id, m.Name, m.Role, m.IsActive, m.AllZones, m.ZoneIds, m.Suspension != Suspension.None))
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<Guid?> OwnerAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        await db.Memberships.IgnoreQueryFilters()
            .Where(m => m.OrganizationId == organizationId && m.Role == MemberRole.Owner)
            .Select(m => (Guid?)m.AccountId)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyDictionary<Guid, string>> NamesAsync(IReadOnlyCollection<Guid> organizationIds, CancellationToken cancellationToken = default) =>
        await db.Organizations.IgnoreQueryFilters()
            .Where(o => organizationIds.Contains(o.Id))
            .ToDictionaryAsync(o => o.Id, o => o.Name, cancellationToken)
            .ConfigureAwait(false);

    public async Task<OrganizationProfile?> CurrentAsync(CancellationToken cancellationToken = default) =>
        await db.Organizations
            .Select(o => new OrganizationProfile(o.Id, o.Name, o.TimeZone, o.DefaultContentSeconds, o.ScreenSettingsCode) { Language = o.Language })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<ZoneSummary>> ZonesAsync(CancellationToken cancellationToken = default) =>
        await db.Zones
            .OrderByDescending(z => z.IsDefault).ThenBy(z => z.NormalizedName)
            .Select(z => new ZoneSummary(z.Id, z.Name, z.IsDefault, z.SyncScreens))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<int> LosingAsync(Guid left, Guid joined, CancellationToken cancellationToken = default) =>
        (await db.Memberships.Where(m => m.IsActive && !m.AllZones).Select(m => m.ZoneIds).ToListAsync(cancellationToken).ConfigureAwait(false))
            .Count(zones => zones.Contains(left) && !zones.Contains(joined));

    /// <summary>
    /// A new organization and its default zone, to be saved with its first member or the invitation of its owner.
    /// <paramref name="freeEndsAt"/> applies to Free only (facturation.md, rule 2).
    /// </summary>
    internal Organization Add(string name, string? timeZone, string? language, Plan plan, DateTimeOffset freeEndsAt, DateTimeOffset now)
    {
        var created = new Organization
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            TimeZone = KnownTimeZoneOrUtc(timeZone ?? ""),
            Language = Cultures.IsSupported(language) ? language!.ToLowerInvariant() : Cultures.Default,
            Plan = plan,
            FreeEndsAt = plan == Plan.Free ? freeEndsAt : null,
            CreatedAt = now,
        };
        var defaultZone = DefaultZoneName(created.Language);
        db.Organizations.Add(created);
        db.Zones.Add(new Zone
        {
            Id = Guid.CreateVersion7(),
            OrganizationId = created.Id,
            Name = defaultZone,
            NormalizedName = defaultZone.ToUpperInvariant(),
            IsDefault = true,
        });
        return created;
    }

    private string DefaultZoneName(string language)
    {
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
        try
        {
            return localizer["DefaultZoneName"];
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    /// <summary>A zone the settings page offers, so that the organization can be saved as it is.</summary>
    private static string KnownTimeZoneOrUtc(string timeZone) =>
        Management.TimeZones.IsKnown(timeZone) ? timeZone : Management.TimeZones.Utc;
}
