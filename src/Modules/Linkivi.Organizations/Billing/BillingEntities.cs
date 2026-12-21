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

    public int Id { get; set; } = SingleId;

    /// <summary>CHF per screen and per month, excluding VAT.</summary>
    public decimal EssentialPrice { get; set; } = 12m;

    public decimal ProPrice { get; set; } = 20m;

    /// <summary>The months a year paid at once does not cost; 0 offers no yearly payment.</summary>
    public int AnnualFreeMonths { get; set; } = 2;

    public string? EssentialProductId { get; set; }

    public string? ProProductId { get; set; }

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

    public static decimal WithVat(decimal price) => Math.Round(price * (100 + VatPercent) / 100, 2, MidpointRounding.AwayFromZero);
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

    /// <summary>The payment date the renewal reminders were sent for, and how many (facturation.md, rule 18): a new period starts again.</summary>
    public DateTimeOffset? RenewalRemindedEnd { get; set; }

    public int RenewalRemindersSent { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>What the subscription costs per period, excluding VAT.</summary>
    public decimal Amount(int annualFreeMonths) => PeriodPrice(MonthlyPrice, Period, annualFreeMonths) * Screens;

    /// <summary>A year costs 12 months less the months offered.</summary>
    public static decimal PeriodPrice(decimal monthly, BillingPeriod period, int annualFreeMonths) =>
        period == BillingPeriod.Yearly ? monthly * (12 - annualFreeMonths) : monthly;
}
