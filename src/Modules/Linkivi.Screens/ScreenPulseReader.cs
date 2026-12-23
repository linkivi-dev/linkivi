using Linkivi.Screens.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens;

internal sealed class ScreenPulseReader(ScreensDbContext db, TimeProvider clock) : IScreenPulse
{
    public async Task<ScreenPulse> ReadAsync(DateTimeOffset since, CancellationToken cancellationToken = default)
    {
        var silentSince = clock.GetUtcNow() - IScreenCensus.OfflineAfter;
        var total = await db.Screens.IgnoreQueryFilters().CountAsync(cancellationToken).ConfigureAwait(false);
        var online = await db.Contacts.IgnoreQueryFilters().CountAsync(c => c.LastSeenAt >= silentSince, cancellationToken).ConfigureAwait(false);
        var lost = await db.Contacts.IgnoreQueryFilters().Where(c => c.LastSeenAt >= since && c.LastSeenAt < silentSince)
            .GroupBy(c => c.OrganizationId).Select(g => g.Count()).ToListAsync(cancellationToken).ConfigureAwait(false);
        return new ScreenPulse(total, online, lost.Sum(), lost.Count);
    }
}
