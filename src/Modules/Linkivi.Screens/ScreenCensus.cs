using Linkivi.Accounts.Contracts;
using Linkivi.Screens.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens;

/// <summary>Every screen with its last contact, across organizations, for the platform's console (administration.md, rule 1).</summary>
internal sealed class ScreenCensus(ScreensDbContext db, ISignedInPerson person, TimeProvider clock) : IScreenCensus
{
    public async Task<IReadOnlyList<CensusScreen>> ListAsync(Guid? organizationId = null, CancellationToken cancellationToken = default)
    {
        if (person.Account is not { IsSuperAdmin: true })
        {
            throw new UnauthorizedAccessException("Only the Linkivi team lists the screens of every organization.");
        }

        var silentSince = clock.GetUtcNow() - IScreenCensus.OfflineAfter;
        var screens = db.Screens.IgnoreQueryFilters().AsNoTracking();
        var contacts = db.Contacts.IgnoreQueryFilters().AsNoTracking();
        if (organizationId is { } id)
        {
            screens = screens.Where(s => s.OrganizationId == id);
            contacts = contacts.Where(c => c.OrganizationId == id);
        }

        var seen = await contacts.ToDictionaryAsync(c => c.ScreenId, cancellationToken).ConfigureAwait(false);
        var listed = await screens.Select(s => new { s.Id, s.OrganizationId, s.Name, s.ZoneId, s.PairedAt })
            .OrderBy(s => s.Name).ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. listed.Select(s =>
        {
            var contact = seen.GetValueOrDefault(s.Id);
            return new CensusScreen(s.Id, s.OrganizationId, s.Name, s.ZoneId, contact?.PlayerType, s.PairedAt,
                contact?.LastSeenAt is not { } last || last < silentSince);
        })];
    }
}
