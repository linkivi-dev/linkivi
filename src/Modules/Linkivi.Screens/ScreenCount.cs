using Linkivi.Screens.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens;

/// <summary>The screens of each organization, across organizations, for the billing of the server (ADR 0038).</summary>
internal sealed class ScreenCount(ScreensDbContext db) : IScreenCount
{
    public async Task<IReadOnlyDictionary<Guid, int>> CountAsync(IReadOnlyCollection<Guid> organizationIds, CancellationToken cancellationToken = default) =>
        await db.Screens.IgnoreQueryFilters().AsNoTracking()
            .Where(s => organizationIds.Contains(s.OrganizationId))
            .GroupBy(s => s.OrganizationId)
            .ToDictionaryAsync(g => g.Key, g => g.Count(), cancellationToken)
            .ConfigureAwait(false);
}
