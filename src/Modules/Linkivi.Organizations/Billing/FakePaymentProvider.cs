using System.Collections.Concurrent;
using System.Globalization;

namespace Linkivi.Organizations.Billing;

/// <summary>
/// The payment provider of the tests, the demo and the developer's computer (ADR 0038): it keeps its subscriptions in memory, and its
/// payment page is a page of Linkivi (<see cref="CheckoutPath"/>) that accepts any payment. A notice is signed « fake » and names the subscription.
/// </summary>
internal sealed class FakePaymentProvider(TimeProvider clock) : IPaymentProvider
{
    public const string CheckoutPath = "/billing/fake/";

    public const string Signature = "fake";

    public const string Card = "Visa •••• 4242";

    private readonly ConcurrentDictionary<string, CheckoutRequest> checkouts = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, SubscriptionSnapshot> subscriptions = new(StringComparer.Ordinal);
    private int next;

    public const string Account = "fake:test";

    public Task<bool> ReadyAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);

    public Task<string?> AccountAsync(CancellationToken cancellationToken = default) => Task.FromResult<string?>(Account);

    /// <summary>The changes asked, latest last, for the tests.</summary>
    public ConcurrentQueue<(string Id, PriceLine Price, Proration Proration)> Changes { get; } = new();

    public Task<string> CreateProductAsync(string name, CancellationToken cancellationToken = default) => Task.FromResult("prod_" + NewId());

    public Task<string> CreateTaxRateAsync(decimal percent, CancellationToken cancellationToken = default) => Task.FromResult("txr_" + NewId());

    public Task<Uri> CheckoutAsync(CheckoutRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var token = "cs_" + NewId();
        checkouts[token] = request;
        return Task.FromResult(new Uri(request.SuccessUrl, CheckoutPath + token));
    }

    public CheckoutRequest? Checkout(string token) => checkouts.GetValueOrDefault(token);

    /// <summary>What Stripe does once the card is accepted: the subscription exists, trialing until the end of the trial when there is one.</summary>
    public SubscriptionSnapshot? Pay(string token)
    {
        if (!checkouts.TryRemove(token, out var request))
        {
            return null;
        }

        var now = clock.GetUtcNow();
        var price = request.Price;
        var end = request.TrialEnd ?? (price.Period == BillingPeriod.Yearly ? now.AddYears(1) : now.AddMonths(1));
        var id = "sub_" + NewId();
        return subscriptions[id] = new SubscriptionSnapshot(
            id, "cus_" + NewId(), request.OrganizationId, price.Plan, price.Period, price.MonthlyPrice, price.Screens,
            request.TrialEnd is null ? ProviderStatus.Active : ProviderStatus.Trialing, now, end, null, Card);
    }

    public Task<Uri> PortalAsync(string customerId, Uri returnUrl, CancellationToken cancellationToken = default) => Task.FromResult(returnUrl);

    public Task<SubscriptionSnapshot?> ReadAsync(string providerId, CancellationToken cancellationToken = default) =>
        Task.FromResult(subscriptions.GetValueOrDefault(providerId));

    public Task ChangeAsync(string providerId, PriceLine price, Proration proration, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(price);
        Changes.Enqueue((providerId, price, proration));
        Update(providerId, s => s with
        {
            Plan = price.Plan,
            MonthlyPrice = price.MonthlyPrice,
            Screens = price.Screens,
            StorageGigabytes = price.Storage?.Gigabytes ?? 0,
            StoragePrice = price.Storage?.MonthlyPrice ?? 0
        });
        return Task.CompletedTask;
    }

    public Task ResumeAsync(string providerId, CancellationToken cancellationToken = default)
    {
        Update(providerId, s => s with { CancelsAt = null });
        return Task.CompletedTask;
    }

    /// <summary>What the customer or the bank does at Stripe: a refused payment, a cancellation, an end.</summary>
    public SubscriptionSnapshot? Update(string providerId, Func<SubscriptionSnapshot, SubscriptionSnapshot> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        return subscriptions.TryGetValue(providerId, out var found) ? subscriptions[providerId] = change(found) : null;
    }

    public Task<string?> ReadNoticeAsync(string body, string? signature, CancellationToken cancellationToken = default) =>
        Task.FromResult(signature == Signature && subscriptions.ContainsKey(body) ? body : null);

    private string NewId() => Interlocked.Increment(ref next).ToString("D6", CultureInfo.InvariantCulture) + Guid.NewGuid().ToString("N")[..8];
}
