using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Organizations.Billing;

/// <summary>The prices of Console › Offres (administration.md, rule 18), and what is made once at the payment provider for them.</summary>
internal sealed class BillingCatalog(OrganizationsDbContext db, IPaymentProvider provider, TimeProvider clock)
{
    /// <summary>The line of the prices; the default prices until the team saves its own.</summary>
    public async Task<BillingSettings> ReadAsync(CancellationToken cancellationToken = default) =>
        await db.BillingSettings.SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) ?? new BillingSettings();

    /// <summary>Refused (false) outside 0.01 to 10 000 CHF or 0 to 11 months. Running subscriptions keep their price (facturation.md, rule 15).</summary>
    public async Task<bool> SaveAsync(decimal essential, decimal pro, int annualFreeMonths, CancellationToken cancellationToken = default)
    {
        if (!Valid(essential) || !Valid(pro) || annualFreeMonths is < 0 or > BillingSettings.FreeMonthsMax)
        {
            return false;
        }

        var settings = await Tracked(cancellationToken).ConfigureAwait(false);
        settings.EssentialPrice = essential;
        settings.ProPrice = pro;
        settings.AnnualFreeMonths = annualFreeMonths;
        settings.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>The price line of a subscription, its product and the VAT rate made at the provider the first time.</summary>
    public async Task<PriceLine> LineAsync(Plan plan, decimal monthlyPrice, BillingPeriod period, int screens, CancellationToken cancellationToken = default)
    {
        var settings = await Tracked(cancellationToken).ConfigureAwait(false);
        var account = await provider.AccountAsync(cancellationToken).ConfigureAwait(false);
        if (settings.ProviderAccount != account)
        {
            (settings.EssentialProductId, settings.ProProductId, settings.TaxRateId, settings.ProviderAccount) = (null, null, null, account);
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

        settings.TaxRateId ??= await provider.CreateTaxRateAsync(BillingSettings.VatPercent, cancellationToken).ConfigureAwait(false);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new PriceLine(plan, monthlyPrice, period, settings.AnnualFreeMonths, product, settings.TaxRateId, Math.Max(1, screens));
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
