using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Organizations;

/// <summary>The offer of the current organization, read once per request (facturation.md, rules 1 to 4).</summary>
internal sealed class CurrentOffer(OrganizationsDbContext db) : IOffers
{
    private OfferStatus? read;

    public async Task<OfferStatus?> CurrentAsync(CancellationToken cancellationToken = default) =>
        read ??= await db.Organizations.AsNoTracking()
            .Select(o => new OfferStatus(o.Plan, o.FreeEndsAt, o.Suspension, o.SuspendedAt))
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
}
