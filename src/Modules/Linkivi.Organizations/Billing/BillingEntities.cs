using Linkivi.Modularity;
using Linkivi.Organizations.Contracts;

namespace Linkivi.Organizations.Billing;

/// <summary>How often a subscription is paid (facturation.md, rule 6).</summary>
public enum BillingPeriod
{
    Monthly,
    Yearly,
}

/// <summary>Where a subscription stands at Stripe, as Linkivi keeps it (ADR 0038).</summary>
public enum SubscriptionState
{
    Active,

    /// <summary>A payment was refused: a new card is awaited (rule 13).</summary>
    PastDue,

    Ended,
}

/// <summary>
/// The prices of the platform (facturation.md, rule 15; administration.md, rule 18): one line, set in Console › Offres, outside any organization.
/// The ids of what is made once at Stripe (products, VAT rate) are kept here too.
/// </summary>
internal sealed class BillingSettings
{
    public const int SingleId = 1;

    /// <summary>Swiss VAT, added to the prices excluding VAT (rule 7).</summary>
    public const decimal VatPercent = 8.1m;

    public const decimal PriceMax = 10_000m;

    public const int FreeMonthsMax = 11;

    /// <summary>The largest addition of storage, in GB.</summary>
    public const int StorageStepMax = 10_000;

    public int Id { get; set; } = SingleId;

    /// <summary>CHF per screen and per month, excluding VAT.</summary>
    public decimal EssentialPrice { get; set; } = 12m;

    public decimal ProPrice { get; set; } = 20m;

    /// <summary>The months a year paid at once does not cost; 0 offers no yearly payment.</summary>
    public int AnnualFreeMonths { get; set; } = 2;

    /// <summary>The limits of the offers (rule 19).</summary>
    public PlanLimits Trial { get; set; } = new(500, 5, 2);

    public PlanLimits Essential { get; set; } = new(500, 15, 20);

    public PlanLimits Pro { get; set; } = new(2048, 60, 100);

    /// <summary>What one addition of storage gives (rule 20), and its price in CHF per month, excluding VAT.</summary>
    public int StorageStepGigabytes { get; set; } = 50;

    public decimal StorageStepPrice { get; set; } = 10m;

    public string? EssentialProductId { get; set; }

    public string? ProProductId { get; set; }

    public string? StorageProductId { get; set; }

    public string? TaxRateId { get; set; }

    /// <summary>The Stripe account and mode the products and the tax rate were made in (« acct_1Q…:test »): another one makes them again.</summary>
    public string? ProviderAccount { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public decimal PriceOf(Plan plan) => plan switch
    {
        Plan.Essential => EssentialPrice,
        Plan.Pro => ProPrice,
        _ => throw new ArgumentOutOfRangeException(nameof(plan), plan, "Only Essential and Pro are sold online."),
    };

    public OfferTerms Terms => new(EssentialPrice, ProPrice, AnnualFreeMonths, Trial, Essential, Pro, StorageStepGigabytes, StorageStepPrice);

    /// <summary>Null for On premise, which has no limit.</summary>
    public PlanLimits? LimitsOf(Plan plan) => plan switch
    {
        Plan.Free => Trial,
        Plan.Essential => Essential,
        Plan.Pro => Pro,
        _ => null,
    };

    public static decimal WithVat(decimal price) => Math.Round(price * (100 + VatPercent) / 100, 2, MidpointRounding.AwayFromZero);
}

/// <summary>
/// What a subscription is billed for, whatever the period: the offer and its price per screen, the screens, and the storage in addition with its
/// whole price per month (ADR 0042).
/// </summary>
internal sealed record BilledTerms(Plan Plan, decimal MonthlyPrice, int Screens, int StorageGigabytes, decimal StoragePrice)
{
    /// <summary>The amount per period, excluding VAT.</summary>
    public decimal Amount(BillingPeriod period, int annualFreeMonths) =>
        Subscription.PeriodPrice(MonthlyPrice, period, annualFreeMonths) * Screens + Subscription.PeriodPrice(StoragePrice, period, annualFreeMonths);
}

/// <summary>The card subscription of an organization (ADR 0038), copied from Stripe at each of its notices.</summary>
internal sealed class Subscription : IOrganizationOwned
{
    public const int IdMaxLength = 255;

    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public required string CustomerId { get; set; }

    public required string ProviderId { get; set; }

    /// <summary>The offer paid now; while a move to Essential waits for the end of the period, still Pro.</summary>
    public Plan Plan { get; set; }

    public BillingPeriod Period { get; set; }

    /// <summary>CHF per screen and per month, excluding VAT, fixed the day the offer was taken (rule 15).</summary>
    public decimal MonthlyPrice { get; set; }

    public int Screens { get; set; }

    public DateTimeOffset? PeriodStart { get; set; }

    public DateTimeOffset? PeriodEnd { get; set; }

    /// <summary>Nothing taken yet: the trial runs (rule 8).</summary>
    public bool Trialing { get; set; }

    /// <summary>« Visa •••• 4242 ».</summary>
    public string? Card { get; set; }

    public SubscriptionState State { get; set; }

    public DateTimeOffset? PaymentFailedAt { get; set; }

    /// <summary>Cancelled: the offer runs until then (rule 14).</summary>
    public DateTimeOffset? CancelsAt { get; set; }

    /// <summary>A move to Essential waiting for the end of the period (rule 11), and its price.</summary>
    public Plan? NextPlan { get; set; }

    public decimal? NextPrice { get; set; }

    /// <summary>The storage bought in addition to the offer (rule 20), and its whole price per month, excluding VAT.</summary>
    public int StorageGigabytes { get; set; }

    public decimal StoragePrice { get; set; }

    /// <summary>Less storage, waiting for the end of the period (rule 22), and its price.</summary>
    public int? NextStorageGigabytes { get; set; }

    public decimal? NextStoragePrice { get; set; }

    /// <summary>The payment date the renewal reminders were sent for, and how many (facturation.md, rule 18): a new period starts again.</summary>
    public DateTimeOffset? RenewalRemindedEnd { get; set; }

    public int RenewalRemindersSent { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>What was paid for the running period.</summary>
    public BilledTerms Paid => new(Plan, MonthlyPrice, Screens, StorageGigabytes, StoragePrice);

    /// <summary>What the next payment pays, the changes waiting for it included: what the provider is told (ADR 0042).</summary>
    public BilledTerms Billed =>
        new(NextPlan ?? Plan, NextPrice ?? MonthlyPrice, Screens, NextStorageGigabytes ?? StorageGigabytes, NextStoragePrice ?? StoragePrice);

    /// <summary>Storage is sold on a subscription in order (rule 23): neither cancelled nor unpaid.</summary>
    public bool SellsStorage => State == SubscriptionState.Active && CancelsAt is null;

    /// <summary>The changes waiting for the end of the period happen (rules 11 and 22).</summary>
    public void Turn()
    {
        (Plan, MonthlyPrice, _, StorageGigabytes, StoragePrice) = Billed;
        (NextPlan, NextPrice, NextStorageGigabytes, NextStoragePrice) = (null, null, null, null);
    }

    /// <summary>A year costs 12 months less the months offered.</summary>
    public static decimal PeriodPrice(decimal monthly, BillingPeriod period, int annualFreeMonths) =>
        period == BillingPeriod.Yearly ? monthly * (12 - annualFreeMonths) : monthly;
}
