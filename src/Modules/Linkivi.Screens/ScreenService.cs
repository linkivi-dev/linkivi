using Linkivi.Accounts.Contracts;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens;

/// <summary>The screens of the current organization: list, read, change, delete (spec ecrans.md, rules 6 to 12).</summary>
internal sealed class ScreenService(
    ScreensDbContext db, ScreenAccess access, ScreenDirectory directory, IPublishedPlaylists playlists,
    IAccountDirectory accounts, ScreenSignals signals)
{
    public async Task<ScreenChoices> ChoicesAsync(CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        return new ScreenChoices(snapshot.Zones.Where(z => access.Sees(z.Id)).ToList(), snapshot.Playlists);
    }

    /// <summary>The screens the person sees, grouped by zone, by name within a zone (rule 8).</summary>
    public async Task<ScreenListing> ListAsync(CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var screens = await db.Screens.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        var contacts = await db.Contacts.AsNoTracking().ToDictionaryAsync(c => c.ScreenId, cancellationToken).ConfigureAwait(false);
        var groups = snapshot.Zones.Where(z => access.Sees(z.Id))
            .Select(zone => new ZoneGroup(zone, screens.Where(s => snapshot.ZoneOf(s) == zone.Id)
                .OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(s => s.PairedAt)
                .Select(s =>
                {
                    var contact = contacts.GetValueOrDefault(s.Id);
                    return new ScreenRow(s.Id, s.Name, snapshot.StateOf(s, contact), DeviceOf(contact), snapshot.PlaylistOf(s.PlaylistId)?.Name);
                })
                .ToList()))
            .Where(g => g.Screens.Count > 0)
            .ToList();
        return new ScreenListing(groups);
    }

    public async Task<ScreenDetails?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        if (await db.Screens.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id, cancellationToken).ConfigureAwait(false) is not { } screen
            || !access.Sees(snapshot.ZoneOf(screen)))
        {
            return null;
        }

        var contact = await db.Contacts.AsNoTracking().SingleOrDefaultAsync(c => c.ScreenId == id, cancellationToken).ConfigureAwait(false);
        var pairedBy = (await accounts.FindAsync([screen.PairedBy], cancellationToken).ConfigureAwait(false)).GetValueOrDefault(screen.PairedBy);
        var preview = screen.PlaylistId is { } playlistId
            ? (await playlists.FindAsync(playlistId, cancellationToken).ConfigureAwait(false))?.Contents.Select(c => c.MediaId).OfType<Guid>().FirstOrDefault()
            : null;
        return new ScreenDetails(
            screen.Id, screen.Name, snapshot.ZoneOf(screen), screen.PlaylistId, snapshot.PlaylistOf(screen.PlaylistId)?.Name,
            snapshot.StateOf(screen, contact), DeviceOf(contact), screen.PairedAt, pairedBy?.DisplayName ?? "",
            preview == Guid.Empty ? null : preview, screen.Version);
    }

    /// <summary>Name, zone and playlist at once (rules 9 and 12): the device is told at once when what it shows changes.</summary>
    public async Task<ScreenOutcome> UpdateAsync(Guid id, uint version, string? name, Guid zoneId, Guid? playlistId, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        if (await db.Screens.SingleOrDefaultAsync(s => s.Id == id, cancellationToken).ConfigureAwait(false) is not { } screen
            || !access.Sees(snapshot.ZoneOf(screen)))
        {
            return ScreenOutcome.NotFound;
        }

        if (screen.Version != version)
        {
            return ScreenOutcome.Changed;
        }

        if (Check(name, out var trimmed) is { } refused)
        {
            return refused;
        }

        if (!snapshot.Zones.Any(z => z.Id == zoneId) || !access.Sees(zoneId))
        {
            return ScreenOutcome.ZoneRefused;
        }

        if (playlistId is not null && snapshot.PlaylistOf(playlistId) is null)
        {
            return ScreenOutcome.PlaylistRefused;
        }

        var before = snapshot.RevisionOf(screen);
        (screen.Name, screen.ZoneId, screen.PlaylistId) = (trimmed, zoneId, playlistId);
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return ScreenOutcome.Changed;
        }

        if (snapshot.RevisionOf(screen) is var after && after != before)
        {
            signals.Notify(screen.Id, after);
        }

        return ScreenOutcome.Done;
    }

    /// <summary>The token is worth nothing from now on; a listening device is told at once (rule 10).</summary>
    public async Task<ScreenOutcome> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        if (await db.Screens.SingleOrDefaultAsync(s => s.Id == id, cancellationToken).ConfigureAwait(false) is not { } screen
            || !access.Sees(snapshot.ZoneOf(screen)))
        {
            return ScreenOutcome.NotFound;
        }

        db.Screens.Remove(screen);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        signals.Close(id);
        return ScreenOutcome.Done;
    }

    public static ScreenOutcome? Check(string? name, out string trimmed)
    {
        trimmed = name?.Trim() ?? "";
        return trimmed.Length == 0 ? ScreenOutcome.NameMissing
            : trimmed.Length > Screen.NameMaxLength ? ScreenOutcome.NameTooLong
            : null;
    }

    private static DeviceView DeviceOf(ScreenContact? contact) => new(contact?.LastSeenAt, contact?.PlayerType, contact?.PlayerVersion);
}
