using Linkivi.Organizations.Journal;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Linkivi.Organizations.Management;

internal enum ZoneOutcome
{
    Done,
    NameMissing,
    NameTooLong,
    NameTaken,
    NotFound,
    DefaultZone,
}

public sealed record ZoneRow(Guid Id, string Name, bool IsDefault, bool SyncScreens = false);

/// <summary>Zones of the current organization (spec organisations.md, rules 19 to 21).</summary>
internal sealed class ZoneService(OrganizationsDbContext db, OrganizationAccess access, JournalWriter journal)
{
    /// <summary>The default zone first, then the others by name.</summary>
    public async Task<IReadOnlyList<ZoneRow>> ListAsync(CancellationToken cancellationToken = default)
    {
        access.DemandView();
        return await db.Zones
            .OrderByDescending(z => z.IsDefault).ThenBy(z => z.NormalizedName)
            .Select(z => new ZoneRow(z.Id, z.Name, z.IsDefault, z.SyncScreens))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<ZoneRow?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.Demand();
        return await db.Zones.Where(z => z.Id == id)
            .Select(z => new ZoneRow(z.Id, z.Name, z.IsDefault, z.SyncScreens))
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<ZoneOutcome> CreateAsync(string? name, CancellationToken cancellationToken = default)
    {
        access.Demand();
        var check = await CheckNameAsync(name, except: null, cancellationToken).ConfigureAwait(false);
        if (check != ZoneOutcome.Done)
        {
            return check;
        }

        var trimmed = name!.Trim();
        db.Zones.Add(new Zone { Id = Guid.CreateVersion7(), Name = trimmed, NormalizedName = Normalize(trimmed) });
        journal.Add(JournalAction.ZoneCreated, details: new JournalDetails { Name = trimmed });
        return await SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<ZoneOutcome> RenameAsync(Guid id, string? name, CancellationToken cancellationToken = default)
    {
        access.Demand();
        if (await db.Zones.SingleOrDefaultAsync(z => z.Id == id, cancellationToken).ConfigureAwait(false) is not { } zone)
        {
            return ZoneOutcome.NotFound;
        }

        var check = await CheckNameAsync(name, except: id, cancellationToken).ConfigureAwait(false);
        if (check != ZoneOutcome.Done)
        {
            return check;
        }

        var former = zone.Name;
        zone.Name = name!.Trim();
        zone.NormalizedName = Normalize(zone.Name);
        if (former != zone.Name)
        {
            journal.Add(JournalAction.ZoneRenamed, details: new JournalDetails { Name = former, NewName = zone.Name });
        }
        return await SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Synchronized screens on or off, the default zone too (rule 21 bis): the screens take it at the next « Publier ».</summary>
    public async Task<ZoneOutcome> SetSyncAsync(Guid id, bool on, CancellationToken cancellationToken = default)
    {
        access.Demand();
        if (await db.Zones.SingleOrDefaultAsync(z => z.Id == id, cancellationToken).ConfigureAwait(false) is not { } zone)
        {
            return ZoneOutcome.NotFound;
        }

        zone.SyncScreens = on;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ZoneOutcome.Done;
    }

    /// <summary>The default zone stays (rule 20).</summary>
    public async Task<ZoneOutcome> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.Demand();
        var zone = await db.Zones.SingleOrDefaultAsync(z => z.Id == id, cancellationToken).ConfigureAwait(false);
        if (zone is null)
        {
            return ZoneOutcome.NotFound;
        }

        if (zone.IsDefault)
        {
            return ZoneOutcome.DefaultZone;
        }

        var limited = await db.Memberships.Where(m => m.ZoneIds.Contains(id)).ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var membership in limited)
        {
            membership.ZoneIds = membership.ZoneIds.Where(z => z != id).ToList();
        }

        foreach (var invitation in await db.Invitations.Where(i => i.ZoneIds.Contains(id)).ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            invitation.ZoneIds = invitation.ZoneIds.Where(z => z != id).ToList();
        }

        db.Zones.Remove(zone);
        journal.Add(JournalAction.ZoneDeleted, details: new JournalDetails
        {
            Name = zone.Name,
            Accounts = limited.Where(m => !m.AllZones).Select(m => m.AccountId).ToList(),
        });
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ZoneOutcome.Done;
    }

    /// <summary>
    /// The members limited to this zone, and whether it is their only one: deleting it takes it out
    /// of their zones, and those left with none see no screen (rules 21 and 22).
    /// </summary>
    public async Task<IReadOnlyList<(Guid AccountId, bool LastZone)>> MembersLimitedToAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.Demand();
        return (await db.Memberships.Where(m => !m.AllZones && m.ZoneIds.Contains(id))
                .Select(m => new { m.AccountId, m.ZoneIds }).ToListAsync(cancellationToken).ConfigureAwait(false))
            .Select(m => (m.AccountId, m.ZoneIds.Count == 1))
            .ToList();
    }

    private async Task<ZoneOutcome> CheckNameAsync(string? name, Guid? except, CancellationToken cancellationToken)
    {
        var trimmed = name?.Trim() ?? "";
        if (trimmed.Length == 0)
        {
            return ZoneOutcome.NameMissing;
        }

        if (trimmed.Length > Zone.NameMaxLength)
        {
            return ZoneOutcome.NameTooLong;
        }

        var normalized = Normalize(trimmed);
        var taken = await db.Zones.AnyAsync(z => z.NormalizedName == normalized && z.Id != except, cancellationToken).ConfigureAwait(false);
        return taken ? ZoneOutcome.NameTaken : ZoneOutcome.Done;
    }

    /// <summary>Two administrators creating the same name at once: the unique index decides.</summary>
    private async Task<ZoneOutcome> SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return ZoneOutcome.Done;
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            return ZoneOutcome.NameTaken;
        }
    }

    private static string Normalize(string name) => name.ToUpperInvariant();
}
