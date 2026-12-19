using System.Globalization;
using Linkivi.Integrations.Contracts;
using Stripe;
using Stripe.Checkout;
using Plan = Linkivi.Organizations.Contracts.Plan;

namespace Linkivi.Organizations.Billing;

/// <summary>
/// Stripe Billing (ADR 0038): the payment page, the customer's page, the subscription with a price given inline at each change, and its
/// signed notices. Keys from Console › Intégrations, or the server's configuration (<see cref="IPaymentKeys"/>). Amounts in centimes of CHF.
/// </summary>
internal sealed class StripePaymentProvider(IPaymentKeys payment) : IPaymentProvider
{
    private const string Currency = "chf";
    private const string OrganizationKey = "organization_id";
    private const string PlanKey = "plan";
    private const string MonthlyPriceKey = "monthly_price";

    private PaymentKeys? keys;
    private bool read;

    public async Task<bool> ReadyAsync(CancellationToken cancellationToken = default) => await KeysAsync(cancellationToken).ConfigureAwait(false) is not null;

    public async Task<string?> AccountAsync(CancellationToken cancellationToken = default) => (await KeysAsync(cancellationToken).ConfigureAwait(false))?.Account;

    private async Task<PaymentKeys?> KeysAsync(CancellationToken cancellationToken)
    {
        if (!read)
        {
            keys = await payment.GetAsync(cancellationToken).ConfigureAwait(false);
            read = true;
        }

        return keys;
    }

    private async Task<StripeClient> ClientAsync(CancellationToken cancellationToken) =>
        new((await KeysAsync(cancellationToken).ConfigureAwait(false))?.SecretKey ?? throw new InvalidOperationException("Stripe is not plugged."));

    public async Task<string> CreateProductAsync(string name, CancellationToken cancellationToken = default) =>
        (await new ProductService(await ClientAsync(cancellationToken).ConfigureAwait(false)).CreateAsync(new ProductCreateOptions { Name = name }, cancellationToken: cancellationToken).ConfigureAwait(false)).Id;

    public async Task<string> CreateTaxRateAsync(decimal percent, CancellationToken cancellationToken = default) =>
        (await new TaxRateService(await ClientAsync(cancellationToken).ConfigureAwait(false)).CreateAsync(
            new TaxRateCreateOptions { DisplayName = "TVA", Percentage = percent, Inclusive = false, Country = "CH", Jurisdiction = "CH" },
            cancellationToken: cancellationToken).ConfigureAwait(false)).Id;

    public async Task<Uri> CheckoutAsync(CheckoutRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var price = request.Price;
        var options = new SessionCreateOptions
        {
            Mode = "subscription",
            ClientReferenceId = request.OrganizationId.ToString(),
            CustomerEmail = request.OwnerEmail,
            BillingAddressCollection = "required",
            TaxIdCollection = new SessionTaxIdCollectionOptions { Enabled = true },
            SuccessUrl = request.SuccessUrl.ToString(),
            CancelUrl = request.CancelUrl.ToString(),
            LineItems =
            [
                new SessionLineItemOptions
                {
                    Quantity = price.Screens,
                    TaxRates = [price.TaxRateId],
                    PriceData = new SessionLineItemPriceDataOptions
                    {
                        Currency = Currency,
                        Product = price.ProductId,
                        UnitAmount = Centimes(price),
                        Recurring = new SessionLineItemPriceDataRecurringOptions { Interval = Interval(price.Period) },
                    },
                },
            ],
            SubscriptionData = new SessionSubscriptionDataOptions
            {
                TrialEnd = request.TrialEnd?.UtcDateTime,
                Metadata = Metadata(request.OrganizationId, price),
            },
        };
        var session = await new SessionService(await ClientAsync(cancellationToken).ConfigureAwait(false)).CreateAsync(options, cancellationToken: cancellationToken).ConfigureAwait(false);
        return new Uri(session.Url);
    }

    public async Task<Uri> PortalAsync(string customerId, Uri returnUrl, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(returnUrl);
        var session = await new Stripe.BillingPortal.SessionService(await ClientAsync(cancellationToken).ConfigureAwait(false)).CreateAsync(
            new Stripe.BillingPortal.SessionCreateOptions
            {
                Customer = customerId,
                ReturnUrl = returnUrl.ToString(),
                Configuration = (await KeysAsync(cancellationToken).ConfigureAwait(false))?.PortalConfiguration,
            },
            cancellationToken: cancellationToken).ConfigureAwait(false);
        return new Uri(session.Url);
    }

    public async Task<SubscriptionSnapshot?> ReadAsync(string providerId, CancellationToken cancellationToken = default)
    {
        var subscription = await new SubscriptionService(await ClientAsync(cancellationToken).ConfigureAwait(false)).GetAsync(
            providerId, new SubscriptionGetOptions { Expand = ["default_payment_method"] }, cancellationToken: cancellationToken).ConfigureAwait(false);
        if (!subscription.Metadata.TryGetValue(OrganizationKey, out var organization) || !Guid.TryParse(organization, out var organizationId)
            || !subscription.Metadata.TryGetValue(PlanKey, out var planName) || !Enum.TryParse<Plan>(planName, out var plan)
            || !subscription.Metadata.TryGetValue(MonthlyPriceKey, out var monthly)
            || !decimal.TryParse(monthly, NumberStyles.Number, CultureInfo.InvariantCulture, out var monthlyPrice)
            || subscription.Items.Data is not [var item, ..])
        {
            return null;
        }

        var card = subscription.DefaultPaymentMethod?.Card is { } paid
            ? $"{CultureInfo.InvariantCulture.TextInfo.ToTitleCase(paid.Brand ?? "")} •••• {paid.Last4}"
            : null;
        return new SubscriptionSnapshot(
            subscription.Id, subscription.CustomerId, organizationId, plan,
            item.Price?.Recurring?.Interval == "year" ? BillingPeriod.Yearly : BillingPeriod.Monthly,
            monthlyPrice, (int)item.Quantity, Status(subscription.Status),
            At(item.CurrentPeriodStart), At(item.CurrentPeriodEnd),
            subscription.CancelAtPeriodEnd ? At(item.CurrentPeriodEnd) : subscription.CancelAt is { } cancelAt ? At(cancelAt) : null,
            card);
    }

    public async Task ChangeAsync(string providerId, PriceLine price, Proration proration, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(price);
        var service = new SubscriptionService(await ClientAsync(cancellationToken).ConfigureAwait(false));
        var subscription = await service.GetAsync(providerId, cancellationToken: cancellationToken).ConfigureAwait(false);
        var organizationId = Guid.Parse(subscription.Metadata[OrganizationKey]);
        await service.UpdateAsync(providerId, new SubscriptionUpdateOptions
        {
            ProrationBehavior = proration switch
            {
                Proration.ChargeNow => "always_invoice",
                Proration.NextPayment => "create_prorations",
                _ => "none",
            },
            Metadata = Metadata(organizationId, price),
            Items =
            [
                new SubscriptionItemOptions
                {
                    Id = subscription.Items.Data[0].Id,
                    Quantity = price.Screens,
                    TaxRates = [price.TaxRateId],
                    PriceData = new SubscriptionItemPriceDataOptions
                    {
                        Currency = Currency,
                        Product = price.ProductId,
                        UnitAmount = Centimes(price),
                        Recurring = new SubscriptionItemPriceDataRecurringOptions { Interval = Interval(price.Period) },
                    },
                },
            ],
        }, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    public async Task ResumeAsync(string providerId, CancellationToken cancellationToken = default) =>
        await new SubscriptionService(await ClientAsync(cancellationToken).ConfigureAwait(false))
            .UpdateAsync(providerId, new SubscriptionUpdateOptions { CancelAtPeriodEnd = false }, cancellationToken: cancellationToken).ConfigureAwait(false);

    public async Task<string?> ReadNoticeAsync(string body, string? signature, CancellationToken cancellationToken = default)
    {
        if ((await KeysAsync(cancellationToken).ConfigureAwait(false))?.SigningSecret is not { } secret || signature is null)
        {
            return null;
        }

        Event notice;
        try
        {
            notice = EventUtility.ConstructEvent(body, signature, secret, throwOnApiVersionMismatch: false);
        }
        catch (StripeException)
        {
            return null;
        }

        return notice.Data.Object switch
        {
            Session { Mode: "subscription" } session => session.SubscriptionId,
            Stripe.Subscription subscription => subscription.Id,
            _ => null,
        };
    }

    private static long Centimes(PriceLine price) =>
        (long)Math.Round(Subscription.PeriodPrice(price.MonthlyPrice, price.Period, price.AnnualFreeMonths) * 100, MidpointRounding.AwayFromZero);

    private static string Interval(BillingPeriod period) => period == BillingPeriod.Yearly ? "year" : "month";

    private static Dictionary<string, string> Metadata(Guid organizationId, PriceLine price) => new(StringComparer.Ordinal)
    {
        [OrganizationKey] = organizationId.ToString(),
        [PlanKey] = price.Plan.ToString(),
        [MonthlyPriceKey] = price.MonthlyPrice.ToString(CultureInfo.InvariantCulture),
    };

    private static ProviderStatus Status(string status) => status switch
    {
        "trialing" => ProviderStatus.Trialing,
        "active" => ProviderStatus.Active,
        "past_due" or "unpaid" => ProviderStatus.PastDue,
        "canceled" or "incomplete_expired" => ProviderStatus.Ended,
        _ => ProviderStatus.Incomplete,
    };

    private static DateTimeOffset? At(DateTime at) => at == default ? null : new DateTimeOffset(DateTime.SpecifyKind(at, DateTimeKind.Utc));
}
