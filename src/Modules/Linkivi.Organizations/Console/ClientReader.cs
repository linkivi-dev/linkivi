using Linkivi.Accounts.Contracts;
using Linkivi.Organizations.Contracts;
using Linkivi.Screens.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Organizations.Console;

/// <summary>Every client of the platform with its owner and its screens, for the Linkivi team only (administration.md, rules 1 and 2).</summary>
internal sealed class ClientReader(OrganizationsDbContext db, IAccountDirectory accounts, IScreenCensus census, PlatformAccess access)
{
    public async Task<IReadOnlyList<ClientRow>> ListAsync(CancellationToken cancellationToken = default)
    {
        access.Demand();
        var organizations = await db.Organizations.IgnoreQueryFilters().AsNoTracking().OrderBy(o => o.Name).ToListAsync(cancellationToken).ConfigureAwait(false);
        var screens = await census.ListAsync(null, cancellationToken).ConfigureAwait(false);
        return await RowsAsync(organizations, screens, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ClientDetails?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.Demand();
        if (await db.Organizations.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(o => o.Id == id, cancellationToken).ConfigureAwait(false)
            is not { } organization)
        {
            return null;
        }

        var screens = await census.ListAsync(id, cancellationToken).ConfigureAwait(false);
        var row = (await RowsAsync([organization], screens, cancellationToken).ConfigureAwait(false))[0];
        var zones = await db.Zones.IgnoreQueryFilters().Where(z => z.OrganizationId == id)
            .ToDictionaryAsync(z => z.Id, z => z.Name, cancellationToken).ConfigureAwait(false);
        var defaultZone = await db.Zones.IgnoreQueryFilters().Where(z => z.OrganizationId == id && z.IsDefault)
            .Select(z => z.Name).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false) ?? "";
        var members = await db.Memberships.IgnoreQueryFilters().CountAsync(m => m.OrganizationId == id, cancellationToken).ConfigureAwait(false);
        var invitedAt = await OwnerInvitations(id).Select(i => (DateTimeOffset?)i.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        var bought = await db.Subscriptions.IgnoreQueryFilters().Where(s => s.OrganizationId == id && s.State != Billing.SubscriptionState.Ended)
            .Select(s => s.StorageGigabytes).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        var settings = await db.BillingSettings.AsNoTracking().SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) ?? new Billing.BillingSettings();
        return new ClientDetails(
            row, members, zones.Count, organization.SuspensionReason, invitedAt,
            [.. screens.Select(s => new ClientScreen(s.Name, zones.GetValueOrDefault(s.ZoneId, defaultZone), s.Device, s.PairedAt, s.Offline))],
            settings.LimitsOf(organization.Plan) is { } limits ? new ClientStorage(limits.StorageGigabytes, organization.GivenStorageGigabytes, bought) : null);
    }

    private async Task<List<ClientRow>> RowsAsync(List<Organization> organizations, IReadOnlyList<CensusScreen> screens, CancellationToken cancellationToken)
    {
        var ids = organizations.Select(o => o.Id).ToList();
        var owners = await db.Memberships.IgnoreQueryFilters()
            .Where(m => ids.Contains(m.OrganizationId) && m.Role == MemberRole.Owner)
            .ToDictionaryAsync(m => m.OrganizationId, m => m.AccountId, cancellationToken).ConfigureAwait(false);
        var invited = await db.Invitations.IgnoreQueryFilters()
            .Where(i => ids.Contains(i.OrganizationId) && i.Role == MemberRole.Owner && i.Status == InvitationStatus.Pending)
            .GroupBy(i => i.OrganizationId).Select(g => new { g.Key, Email = g.OrderByDescending(i => i.CreatedAt).First().Email })
            .ToDictionaryAsync(i => i.Key, i => i.Email, cancellationToken).ConfigureAwait(false);
        var people = await accounts.FindAsync(owners.Values, cancellationToken).ConfigureAwait(false);
        var paying = (await db.Subscriptions.IgnoreQueryFilters()
            .Where(s => ids.Contains(s.OrganizationId) && s.State != Billing.SubscriptionState.Ended).Select(s => s.OrganizationId)
            .ToListAsync(cancellationToken).ConfigureAwait(false)).ToHashSet();
        var byOrganization = screens.ToLookup(s => s.OrganizationId);
        return [.. organizations.Select(o =>
        {
            var owner = owners.TryGetValue(o.Id, out var account) ? people.GetValueOrDefault(account) : null;
            var mine = byOrganization[o.Id].ToList();
            var state = o.Suspension switch
            {
                Suspension.FreeEnded => ClientState.FreeEnded,
                Suspension.Team => ClientState.SuspendedByTeam,
                Suspension.PaymentEnded => ClientState.PaymentEnded,
                _ when owner is null && invited.ContainsKey(o.Id) => ClientState.Invited,
                _ => ClientState.Active,
            };
            return new ClientRow(
                o.Id, o.Name, owner?.DisplayName, owner?.Email ?? invited.GetValueOrDefault(o.Id), o.Offer,
                mine.Count, mine.Count(s => s.Offline), o.CreatedAt, state, o.TimeZone, paying.Contains(o.Id));
        })];
    }

    private IQueryable<Invitation> OwnerInvitations(Guid organizationId) =>
        db.Invitations.IgnoreQueryFilters()
            .Where(i => i.OrganizationId == organizationId && i.Role == MemberRole.Owner && i.Status == InvitationStatus.Pending)
            .OrderByDescending(i => i.CreatedAt);
}
