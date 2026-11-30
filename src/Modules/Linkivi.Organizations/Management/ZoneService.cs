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

internal sealed record ZoneRow(Guid Id, string Name, bool IsDefault);

/// <summary>Zones of the current organization (spec organisations.md, rules 19 to 21).</summary>
internal sealed class ZoneService(OrganizationsDbContext db, OrganizationAccess access)
{
    /// <summary>The default zone first, then the others by name.</summary>
    public async Task<IReadOnlyList<ZoneRow>> ListAsync(CancellationToken cancellationToken = default)
    {
        access.Demand();
        return await db.Zones
            .OrderByDescending(z => z.IsDefault).ThenBy(z => z.NormalizedName)
            .Select(z => new ZoneRow(z.Id, z.Name, z.IsDefault))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<ZoneRow?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.Demand();
        return await db.Zones.Where(z => z.Id == id)
            .Select(z => new ZoneRow(z.Id, z.Name, z.IsDefault))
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

        zone.Name = name!.Trim();
        zone.NormalizedName = Normalize(zone.Name);
        return await SaveAsync(cancellationToken).ConfigureAwait(false);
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

        db.Zones.Remove(zone);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ZoneOutcome.Done;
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
