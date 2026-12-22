namespace Linkivi.Organizations.Billing;

/// <summary>The storage in addition to the offer (facturation.md, rules 20 to 24; ADR 0042).</summary>
internal sealed partial class BillingService
{
    /// <summary>
    /// The storage in addition becomes <paramref name="gigabytes"/>: more at once, the difference charged now at today's price; less at the end of
    /// the period, nothing paid back; the present storage again calls off a reduction that waits.
    /// </summary>
    public async Task<StorageChange> SetStorageAsync(int gigabytes, CancellationToken cancellationToken = default)
    {
        if (!IsOwner || await RunningAsync(cancellationToken).ConfigureAwait(false) is not { SellsStorage: true } subscription)
        {
            return StorageChange.Refused;
        }

        var settings = await catalog.ReadAsync(cancellationToken).ConfigureAwait(false);
        var difference = gigabytes - subscription.StorageGigabytes;
        if (gigabytes is < 0 or > PlanLimits.StorageGigabytesMax
            || gigabytes % settings.StorageStepGigabytes != 0 && difference % settings.StorageStepGigabytes != 0)
        {
            return StorageChange.Refused;
        }

        if (difference >= 0 && subscription.NextStorageGigabytes is not null)
        {
            // What was already paid for this period is billed again first, without a charge: only the addition is charged.
            (subscription.NextStorageGigabytes, subscription.NextStoragePrice) = (null, null);
            await ChangeAsync(subscription, subscription.Billed, Proration.None, cancellationToken).ConfigureAwait(false);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            if (difference == 0)
            {
                return StorageChange.Kept;
            }
        }

        if (difference == 0)
        {
            return StorageChange.Refused;
        }

        var price = StoragePrice(subscription.StorageGigabytes, subscription.StoragePrice, gigabytes, settings);
        var billed = subscription.Billed with { StorageGigabytes = gigabytes, StoragePrice = price };
        await ChangeAsync(subscription, billed, difference > 0 ? Proration.ChargeNow : Proration.None, cancellationToken).ConfigureAwait(false);
        if (difference > 0)
        {
            (subscription.StorageGigabytes, subscription.StoragePrice) = (gigabytes, price);
        }
        else
        {
            (subscription.NextStorageGigabytes, subscription.NextStoragePrice) = (gigabytes, price);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return difference > 0 ? StorageChange.Added : StorageChange.Reduced;
    }

    /// <summary>An addition is paid at today's price, what was there keeps its own; a reduction keeps its share of the price (rules 20 and 22).</summary>
    internal static decimal StoragePrice(int present, decimal price, int wanted, BillingSettings settings) =>
        Math.Round(
            wanted >= present ? price + settings.StorageStepPrice * (wanted - present) / settings.StorageStepGigabytes : price * wanted / present,
            2, MidpointRounding.AwayFromZero);
}

/// <summary>What became of a change of storage.</summary>
public enum StorageChange
{
    Refused,
    Added,

    /// <summary>Less storage from the end of the period.</summary>
    Reduced,

    /// <summary>A reduction that waited is called off.</summary>
    Kept,
}
