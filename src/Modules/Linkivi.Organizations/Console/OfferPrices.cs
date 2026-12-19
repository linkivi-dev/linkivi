using Linkivi.Organizations.Billing;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Organizations.Console;

/// <summary>What Console › Offres shows (administration.md, rule 18): the prices, and the subscriptions paid by card for each offer.</summary>
public sealed record OfferPricesView(decimal EssentialPrice, decimal ProPrice, int AnnualFreeMonths, int EssentialSubscriptions, int ProSubscriptions);

/// <summary>The prices of the platform, read and set by the Linkivi team only.</summary>
internal sealed class OfferPrices(OrganizationsDbContext db, BillingCatalog catalog, PlatformAccess access)
{
    public async Task<OfferPricesView> ReadAsync(CancellationToken cancellationToken = default)
    {
        access.Demand();
        var settings = await catalog.ReadAsync(cancellationToken).ConfigureAwait(false);
        var counts = await db.Subscriptions.IgnoreQueryFilters().Where(s => s.State != SubscriptionState.Ended)
            .GroupBy(s => s.Plan).ToDictionaryAsync(g => g.Key, g => g.Count(), cancellationToken).ConfigureAwait(false);
        return new OfferPricesView(settings.EssentialPrice, settings.ProPrice, settings.AnnualFreeMonths,
            counts.GetValueOrDefault(Plan.Essential), counts.GetValueOrDefault(Plan.Pro));
    }

    public Task<bool> SaveAsync(decimal essential, decimal pro, int annualFreeMonths, CancellationToken cancellationToken = default)
    {
        access.Demand();
        return catalog.SaveAsync(essential, pro, annualFreeMonths, cancellationToken);
    }
}
