using Linkivi.Accounts.Contracts;
using Linkivi.Organizations.Contracts;
using Linkivi.Organizations.Journal;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Organizations.Management;

internal enum MemberOutcome
{
    Done,
    NotFound,
    NotAllowed,
    Changed,
    NoZone,
}

/// <summary>A member as the Members page lists them.</summary>
public sealed record MemberRow(
    Guid Id, Guid AccountId, string Name, string Email, MemberRole Role, bool IsActive,
    bool AllZones, IReadOnlyList<Guid> ZoneIds, IReadOnlyList<string> ZoneNames, uint Version, bool IsMe)
{
    /// <summary>An Editor or a Viewer limited to zones that no longer exist sees no screen (rule 22).</summary>
    public bool SeesNoScreen => !AllZones && ZoneNames.Count == 0;
}

/// <summary>Members of the current organization: role, zones, deactivation and removal (rules 10 to 18).</summary>
internal sealed class MemberService(
    OrganizationsDbContext db, OrganizationAccess access, IAccountDirectory accounts, ISignedInPerson person, JournalWriter journal)
{
    /// <summary>The owner first, then active members by name, then deactivated ones.</summary>
    public async Task<IReadOnlyList<MemberRow>> ListAsync(CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var memberships = await db.Memberships.ToListAsync(cancellationToken).ConfigureAwait(false);
        var zones = await db.Zones.ToDictionaryAsync(z => z.Id, z => z.Name, cancellationToken).ConfigureAwait(false);
        var people = await accounts.FindAsync(memberships.Select(m => m.AccountId), cancellationToken).ConfigureAwait(false);
        return memberships
            .Where(m => people.ContainsKey(m.AccountId))
            .Select(m => new MemberRow(
                m.Id, m.AccountId, people[m.AccountId].DisplayName, people[m.AccountId].Email, m.Role, m.IsActive,
                m.AllZones, m.ZoneIds, ZoneNames(m.ZoneIds, zones), m.Version, m.AccountId == person.Account?.Id))
            .OrderBy(m => m.Role != MemberRole.Owner).ThenBy(m => !m.IsActive).ThenBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>Role and zones of anyone but the owner and oneself (rules 12 and 13).</summary>
    public async Task<MemberOutcome> UpdateAsync(
        Guid id, MemberRole role, bool allZones, IReadOnlyCollection<Guid> zoneIds, uint version, CancellationToken cancellationToken = default)
    {
        access.Demand();
        if (role == MemberRole.Owner)
        {
            return MemberOutcome.NotAllowed;
        }

        if (await EditableAsync(id, cancellationToken).ConfigureAwait(false) is not { } membership)
        {
            return await MissingAsync(id, cancellationToken).ConfigureAwait(false);
        }

        var scope = await ScopeAsync(role, allZones, zoneIds, cancellationToken).ConfigureAwait(false);
        if (scope is null)
        {
            return MemberOutcome.NoZone;
        }

        var zones = await db.Zones.ToDictionaryAsync(z => z.Id, z => z.Name, cancellationToken).ConfigureAwait(false);
        var before = new JournalDetails
        {
            Role = membership.Role,
            Scope = JournalWriter.Scope(membership.AllZones, membership.ZoneIds, zones),
        };
        db.Entry(membership).Property(m => m.Version).OriginalValue = version;
        membership.Role = role;
        membership.AllZones = scope.Value.AllZones;
        membership.ZoneIds = scope.Value.ZoneIds;
        var after = JournalWriter.Scope(membership.AllZones, membership.ZoneIds, zones);
        if (before.Role != role || !JournalScope.Same(before.Scope!, after))
        {
            journal.Add(JournalAction.MemberChanged, membership.AccountId, new JournalDetails
            {
                RoleBefore = before.Role,
                Role = role,
                ScopeBefore = before.Scope,
                Scope = after,
            });
        }

        return await SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task<MemberOutcome> DeactivateAsync(Guid id, CancellationToken cancellationToken = default) =>
        ChangeAsync(id, JournalAction.MemberDeactivated, m => m.IsActive = false, cancellationToken);

    public Task<MemberOutcome> ReactivateAsync(Guid id, CancellationToken cancellationToken = default) =>
        ChangeAsync(id, JournalAction.MemberReactivated, m => m.IsActive = true, cancellationToken);

    /// <summary>
    /// For good: the account is deleted too, its address free for another organization (rule 18,
    /// ADR 0015). The journal keeps the name the person had.
    /// </summary>
    public async Task<MemberOutcome> RemoveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.Demand();
        if (await EditableAsync(id, cancellationToken).ConfigureAwait(false) is not { } membership)
        {
            return await MissingAsync(id, cancellationToken).ConfigureAwait(false);
        }

        var people = await accounts.FindAsync([membership.AccountId], cancellationToken).ConfigureAwait(false);
        db.Memberships.Remove(membership);
        journal.Add(JournalAction.MemberRemoved, membership.AccountId, new JournalDetails { Name = people.GetValueOrDefault(membership.AccountId)?.DisplayName });
        var outcome = await SaveAsync(cancellationToken).ConfigureAwait(false);
        if (outcome == MemberOutcome.Done)
        {
            await accounts.DeleteAsync(membership.AccountId, cancellationToken).ConfigureAwait(false);
        }

        return outcome;
    }

    /// <summary>
    /// The scope a role gets: the whole organization for an administrator, else the chosen zones of
    /// this organization, at least one. Null when an Editor or a Viewer has no zone.
    /// </summary>
    internal async Task<(bool AllZones, List<Guid> ZoneIds)?> ScopeAsync(
        MemberRole role, bool allZones, IReadOnlyCollection<Guid> zoneIds, CancellationToken cancellationToken)
    {
        if (role.ManagesOrganization() || allZones)
        {
            return (true, []);
        }

        var known = await db.Zones.Where(z => zoneIds.Contains(z.Id)).Select(z => z.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
        return known.Count == 0 ? null : (false, known);
    }

    internal static List<string> ZoneNames(IEnumerable<Guid> ids, IReadOnlyDictionary<Guid, string> zones) =>
        ids.Where(zones.ContainsKey).Select(id => zones[id]).Order(StringComparer.CurrentCultureIgnoreCase).ToList();

    private async Task<MemberOutcome> ChangeAsync(Guid id, JournalAction action, Action<Membership> change, CancellationToken cancellationToken)
    {
        access.Demand();
        if (await EditableAsync(id, cancellationToken).ConfigureAwait(false) is not { } membership)
        {
            return await MissingAsync(id, cancellationToken).ConfigureAwait(false);
        }

        var unchanged = action == JournalAction.MemberDeactivated && !membership.IsActive
            || action == JournalAction.MemberReactivated && membership.IsActive;
        if (unchanged)
        {
            return MemberOutcome.Done;
        }

        change(membership);
        journal.Add(action, membership.AccountId);
        return await SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Neither the owner (rule 16) nor oneself (rule 13) can be changed from the Members page.</summary>
    private async Task<Membership?> EditableAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Memberships.SingleOrDefaultAsync(
            m => m.Id == id && m.Role != MemberRole.Owner && m.AccountId != person.Account!.Id, cancellationToken).ConfigureAwait(false);

    private async Task<MemberOutcome> MissingAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Memberships.AnyAsync(m => m.Id == id, cancellationToken).ConfigureAwait(false) ? MemberOutcome.NotAllowed : MemberOutcome.NotFound;

    private async Task<MemberOutcome> SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return MemberOutcome.Done;
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return MemberOutcome.Changed;
        }
    }
}
