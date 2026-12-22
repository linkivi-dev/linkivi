using Linkivi.Organizations.Contracts;

namespace Linkivi.Organizations.Billing;

/// <summary>How a change of subscription is charged (ADR 0038).</summary>
internal enum Proration
{
    /// <summary>The difference is charged at once (move to Pro, storage added).</summary>
    ChargeNow,

    /// <summary>The difference is added to the next payment (a screen added).</summary>
    NextPayment,

    /// <summary>Nothing for the current period (a screen or storage removed, move to Essential).</summary>
    None,
}

/// <summary>Where a subscription stands at the payment provider.</summary>
internal enum ProviderStatus
{
    /// <summary>The payment page is not finished: nothing to copy yet.</summary>
    Incomplete,
    Trialing,
    Active,
    PastDue,
    Ended,
}

/// <summary>The storage in addition to the offer: one line whatever the additions, with their whole price per month excluding VAT (ADR 0042).</summary>
internal sealed record StorageLine(int Gigabytes, decimal MonthlyPrice, string ProductId);

/// <summary>What a subscription bills: the offer, its monthly price excluding VAT, how it is paid, the product at the provider, and the storage in addition.</summary>
internal sealed record PriceLine(
    Plan Plan, decimal MonthlyPrice, BillingPeriod Period, int AnnualFreeMonths, string ProductId, string TaxRateId, int Screens, StorageLine? Storage = null);

internal sealed record CheckoutRequest(
    Guid OrganizationId, string OwnerEmail, PriceLine Price, DateTimeOffset? TrialEnd, Uri SuccessUrl, Uri CancelUrl);

/// <summary>A subscription as the provider has it.</summary>
internal sealed record SubscriptionSnapshot(
    string ProviderId, string CustomerId, Guid OrganizationId, Plan Plan, BillingPeriod Period, decimal MonthlyPrice, int Screens,
    ProviderStatus Status, DateTimeOffset? PeriodStart, DateTimeOffset? PeriodEnd, DateTimeOffset? CancelsAt, string? Card,
    int StorageGigabytes = 0, decimal StoragePrice = 0);

/// <summary>Stripe, or the fake of the tests (ADR 0038). Linkivi never sees a card.</summary>
internal interface IPaymentProvider
{
    /// <summary>False without the keys: « Choisir une offre » then keeps « Contacter Linkivi ».</summary>
    Task<bool> ReadyAsync(CancellationToken cancellationToken = default);

    /// <summary>The account and mode the keys open (« acct_1Q…:test »): the products and the tax rate made there belong to it.</summary>
    Task<string?> AccountAsync(CancellationToken cancellationToken = default);

    Task<string> CreateProductAsync(string name, CancellationToken cancellationToken = default);

    Task<string> CreateTaxRateAsync(decimal percent, CancellationToken cancellationToken = default);

    /// <summary>The address of the payment page.</summary>
    Task<Uri> CheckoutAsync(CheckoutRequest request, CancellationToken cancellationToken = default);

    /// <summary>The provider's page where the customer changes the card, reads the invoices or cancels.</summary>
    Task<Uri> PortalAsync(string customerId, Uri returnUrl, CancellationToken cancellationToken = default);

    Task<SubscriptionSnapshot?> ReadAsync(string providerId, CancellationToken cancellationToken = default);

    Task ChangeAsync(string providerId, PriceLine price, Proration proration, CancellationToken cancellationToken = default);

    /// <summary>Takes back a cancellation before its end (rule 14).</summary>
    Task ResumeAsync(string providerId, CancellationToken cancellationToken = default);

    /// <summary>The subscription a signed notice of the provider is about; null when the signature is wrong or the notice is of no use.</summary>
    Task<string?> ReadNoticeAsync(string body, string? signature, CancellationToken cancellationToken = default);
}
