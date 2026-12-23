using Stripe;
using Stripe.BillingPortal;

namespace Linkivi.Integrations.Payments;

/// <summary>Stripe itself, through Stripe.net (ADR 0038). Never tried with a real account yet (verifications-reelles.md).</summary>
internal sealed class WebStripeAccount : IStripeAccount
{
    /// <summary>The notices Linkivi reads (BillingEndpoints): the end of a payment page and every change of a subscription.</summary>
    private static readonly List<string> Events =
        ["checkout.session.completed", "customer.subscription.created", "customer.subscription.updated", "customer.subscription.deleted"];

    public async Task<StripeCheck> CheckAsync(string secretKey, CancellationToken cancellationToken)
    {
        try
        {
            var account = await new AccountService(Client(secretKey)).GetSelfAsync(requestOptions: null, cancellationToken).ConfigureAwait(false);
            var name = account.Settings?.Dashboard?.DisplayName ?? account.BusinessProfile?.Name ?? account.Email ?? account.Id;
            return new StripeCheck(StripeOutcome.Accepted, account.Id, name);
        }
        catch (StripeException e) when (e.HttpStatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden)
        {
            return new StripeCheck(StripeOutcome.Refused, Message: e.StripeError?.Message ?? e.Message);
        }
        catch (Exception e) when (e is StripeException or HttpRequestException or TaskCanceledException)
        {
            return new StripeCheck(StripeOutcome.Unreachable, Message: e.Message);
        }
    }

    public async Task<(string Id, string SigningSecret)> CreateWebhookAsync(string secretKey, string address, CancellationToken cancellationToken)
    {
        var endpoint = await new WebhookEndpointService(Client(secretKey)).CreateAsync(
            new WebhookEndpointCreateOptions { Url = address, EnabledEvents = Events, Description = "Linkivi" },
            cancellationToken: cancellationToken).ConfigureAwait(false);
        return (endpoint.Id, endpoint.Secret);
    }

    public async Task<bool> WebhookExistsAsync(string secretKey, string id, CancellationToken cancellationToken)
    {
        try
        {
            var endpoint = await new WebhookEndpointService(Client(secretKey)).GetAsync(id, cancellationToken: cancellationToken).ConfigureAwait(false);
            return endpoint.Deleted != true;
        }
        catch (StripeException e) when (e.HttpStatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    public async Task DeleteWebhookAsync(string secretKey, string id, CancellationToken cancellationToken)
    {
        try
        {
            await new WebhookEndpointService(Client(secretKey)).DeleteAsync(id, cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        catch (StripeException)
        {
        }
    }

    public async Task<string> CreatePortalAsync(string secretKey, CancellationToken cancellationToken)
    {
        var options = new ConfigurationCreateOptions
        {
            Name = "Linkivi",
            Features = new ConfigurationFeaturesOptions
            {
                InvoiceHistory = new ConfigurationFeaturesInvoiceHistoryOptions { Enabled = true },
                PaymentMethodUpdate = new ConfigurationFeaturesPaymentMethodUpdateOptions { Enabled = true },
                CustomerUpdate = new ConfigurationFeaturesCustomerUpdateOptions { Enabled = true, AllowedUpdates = ["address", "email", "tax_id"] },
                SubscriptionCancel = new ConfigurationFeaturesSubscriptionCancelOptions { Enabled = true, Mode = "at_period_end" },
                SubscriptionUpdate = new ConfigurationFeaturesSubscriptionUpdateOptions { Enabled = false },
            },
        };
        return (await new ConfigurationService(Client(secretKey)).CreateAsync(options, cancellationToken: cancellationToken).ConfigureAwait(false)).Id;
    }

    public async Task<int?> UndeliveredAsync(string secretKey, DateTimeOffset from, DateTimeOffset until, CancellationToken cancellationToken)
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        patience.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            var events = await new EventService(Client(secretKey)).ListAsync(
                new EventListOptions
                {
                    DeliverySuccess = false,
                    Types = Events,
                    Created = new DateRangeOptions { GreaterThanOrEqual = from.UtcDateTime, LessThan = until.UtcDateTime },
                    Limit = 100,
                },
                cancellationToken: patience.Token).ConfigureAwait(false);
            return events.Data.Count;
        }
        catch (Exception e) when (e is StripeException or HttpRequestException || (e is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return null;
        }
    }

    private static StripeClient Client(string secretKey) => new(secretKey);
}
