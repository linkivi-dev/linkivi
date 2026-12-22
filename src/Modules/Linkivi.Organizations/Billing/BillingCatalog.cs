using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Organizations.Billing;

/// <summary>The prices of Console › Offres (administration.md, rule 18), and what is made once at the payment provider for them.</summary>
internal sealed class BillingCatalog(OrganizationsDbContext db, IPaymentProvider provider, TimeProvider clock)
{
    /// <summary>The line of the prices; the default prices until the team saves its own.</summary>
    public async Task<BillingSettings> ReadAsync(CancellationToken cancellationToken = default) =>
        await db.BillingSettings.SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) ?? new BillingSettings();

    /// <summary>Refused (false) outside 0.01 to 10 000 CHF or 0 to 11 months, or for a limit out of reach. Running subscriptions keep their price (facturation.md, rule 15); the limits apply to everyone at once (rule 19).</summary>
    public async Task<bool> SaveAsync(OfferTerms terms, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(terms);
        if (!Valid(terms.EssentialPrice) || !Valid(terms.ProPrice) || terms.AnnualFreeMonths is < 0 or > BillingSettings.FreeMonthsMax
            || !terms.Trial.Valid || !terms.Essential.Valid || !terms.Pro.Valid
            || terms.StorageStepGigabytes is <= 0 or > BillingSettings.StorageStepMax || !Valid(terms.StorageStepPrice))
        {
            return false;
        }

        var settings = await Tracked(cancellationToken).ConfigureAwait(false);
        (settings.EssentialPrice, settings.ProPrice, settings.AnnualFreeMonths) = (terms.EssentialPrice, terms.ProPrice, terms.AnnualFreeMonths);
        (settings.Trial, settings.Essential, settings.Pro) = (terms.Trial, terms.Essential, terms.Pro);
        (settings.StorageStepGigabytes, settings.StorageStepPrice) = (terms.StorageStepGigabytes, terms.StorageStepPrice);
        settings.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>The price lines of a subscription, their products and the VAT rate made at the provider the first time.</summary>
    public async Task<PriceLine> LineAsync(BilledTerms terms, BillingPeriod period, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(terms);
        var plan = terms.Plan;
        var settings = await Tracked(cancellationToken).ConfigureAwait(false);
        var account = await provider.AccountAsync(cancellationToken).ConfigureAwait(false);
        if (settings.ProviderAccount != account)
        {
            (settings.EssentialProductId, settings.ProProductId, settings.StorageProductId, settings.TaxRateId, settings.ProviderAccount) =
                (null, null, null, null, account);
        }

        var product = plan == Plan.Pro ? settings.ProProductId : settings.EssentialProductId;
        if (product is null)
        {
            product = await provider.CreateProductAsync(plan == Plan.Pro ? "Linkivi Pro" : "Linkivi Essentiel", cancellationToken).ConfigureAwait(false);
            if (plan == Plan.Pro)
            {
                settings.ProProductId = product;
            }
            else
            {
                settings.EssentialProductId = product;
            }
        }

        if (terms.StorageGigabytes > 0)
        {
            settings.StorageProductId ??= await provider.CreateProductAsync("Linkivi Stockage en plus", cancellationToken).ConfigureAwait(false);
        }

        settings.TaxRateId ??= await provider.CreateTaxRateAsync(BillingSettings.VatPercent, cancellationToken).ConfigureAwait(false);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new PriceLine(
            plan, terms.MonthlyPrice, period, settings.AnnualFreeMonths, product, settings.TaxRateId, Math.Max(1, terms.Screens),
            terms.StorageGigabytes > 0 ? new StorageLine(terms.StorageGigabytes, terms.StoragePrice, settings.StorageProductId!) : null);
    }

    private static bool Valid(decimal price) => price is > 0 and <= BillingSettings.PriceMax && decimal.Round(price, 2) == price;

    private async Task<BillingSettings> Tracked(CancellationToken cancellationToken)
    {
        if (await db.BillingSettings.SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) is { } found)
        {
            return found;
        }

        var settings = new BillingSettings { UpdatedAt = clock.GetUtcNow() };
        db.BillingSettings.Add(settings);
        return settings;
    }
}
