using Linkivi.Accounts.Contracts;
using Linkivi.Media.Contracts;
using Linkivi.Organizations.Contracts;
using Linkivi.Screens.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Organizations.Billing;

/// <summary>
/// What Réglages › Offre needs to sell and show a subscription (facturation.md, rules 6 to 14 and 19 to 24): the prices and the limits, the storage
/// used in bytes, and the one the Linkivi team gives.
/// </summary>
public sealed record BillingView(bool Ready, OfferTerms Terms, int Screens, SubscriptionView? Subscription, long StorageUsed, int GivenStorageGigabytes)
{
    public decimal EssentialPrice => Terms.EssentialPrice;

    public decimal ProPrice => Terms.ProPrice;

    public int AnnualFreeMonths => Terms.AnnualFreeMonths;

    public PlanLimits? LimitsOf(Plan plan) => plan switch
    {
        Plan.Free => Terms.Trial,
        Plan.Essential => Terms.Essential,
        Plan.Pro => Terms.Pro,
        _ => null,
    };
}

/// <summary>
/// The card subscription of the organization, for its owner. <paramref name="Share"/>: what one franc per month costs from now to the end of the
/// period; nothing during the trial.
/// </summary>
public sealed record SubscriptionView(
    Plan Plan, BillingPeriod Period, decimal MonthlyPrice, int Screens, decimal Amount, DateTimeOffset? PeriodEnd, bool Trialing, string? Card,
    SubscriptionState State, DateTimeOffset? CancelsAt, Plan? NextPlan, decimal? NextAmount, decimal UpgradeEstimate, StorageView Storage, decimal Share)
{
    public bool Running => State != SubscriptionState.Ended;
}

/// <summary>The storage bought in addition to the offer, its price per month excluding VAT, and what waits for the end of the period.</summary>
public sealed record StorageView(int Gigabytes, decimal Price, int? NextGigabytes, decimal NextPrice, bool Sold);

/// <summary>The owner buys, changes, resumes an offer (facturation.md, rules 6 to 14; ADR 0038). Everyone else is refused.</summary>
internal sealed partial class BillingService(
    OrganizationsDbContext db, IPaymentProvider provider, BillingCatalog catalog, SubscriptionSync sync, IScreenCount screens,
    IMediaSpace space, ISignedInPerson person, TimeProvider clock)
{
    /// <summary>The trial must last two more days for the first payment to wait for its end (rule 8).</summary>
    public static readonly TimeSpan TrialMargin = TimeSpan.FromDays(2);

    private bool IsOwner => person.Organization is { Role: MemberRole.Owner, IsActive: true };

    public async Task<BillingView?> ReadAsync(CancellationToken cancellationToken = default)
    {
        if (person.Organization is not { } membership)
        {
            return null;
        }

        var settings = await catalog.ReadAsync(cancellationToken).ConfigureAwait(false);
        var count = await ScreensAsync(membership.OrganizationId, cancellationToken).ConfigureAwait(false);
        var subscription = await db.Subscriptions.AsNoTracking().SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        var given = await db.Organizations.Select(o => o.GivenStorageGigabytes).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return new BillingView(
            await provider.ReadyAsync(cancellationToken).ConfigureAwait(false), settings.Terms, count, subscription is null ? null : View(subscription, settings),
            await space.UsedAsync(cancellationToken).ConfigureAwait(false), given);
    }

    /// <summary>The payment page for a new subscription; null when refused (not the owner, already paying, not for sale).</summary>
    public async Task<Uri?> CheckoutAsync(Plan plan, BillingPeriod period, Uri origin, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(origin);
        if (!IsOwner || !await provider.ReadyAsync(cancellationToken).ConfigureAwait(false) || plan is not (Plan.Essential or Plan.Pro) || !Enum.IsDefined(period)
            || await db.Organizations.SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) is not { } organization
            || organization.Suspension == Suspension.Team
            || await db.Subscriptions.AnyAsync(s => s.State != SubscriptionState.Ended, cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        var settings = await catalog.ReadAsync(cancellationToken).ConfigureAwait(false);
        if (period == BillingPeriod.Yearly && settings.AnnualFreeMonths == 0)
        {
            return null;
        }

        var count = await ScreensAsync(organization.Id, cancellationToken).ConfigureAwait(false);
        var line = await catalog.LineAsync(new BilledTerms(plan, settings.PriceOf(plan), count, 0, 0), period, cancellationToken).ConfigureAwait(false);
        var trialEnd = organization.Plan == Plan.Free && organization.Suspension == Suspension.None
            && organization.FreeEndsAt is { } end && end - clock.GetUtcNow() > TrialMargin ? end : (DateTimeOffset?)null;
        return await provider.CheckoutAsync(
            new CheckoutRequest(organization.Id, person.Account!.Email, line, trialEnd,
                new Uri(origin, "/organization/offer?paid=1"), new Uri(origin, "/organization/offer?choose=1")),
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<Uri?> PortalAsync(Uri origin, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(origin);
        return IsOwner && await provider.ReadyAsync(cancellationToken).ConfigureAwait(false) && await RunningAsync(cancellationToken).ConfigureAwait(false) is { } subscription
            ? await provider.PortalAsync(subscription.CustomerId, new Uri(origin, "/organization/offer"), cancellationToken).ConfigureAwait(false)
            : null;
    }

    /// <summary>Essential to Pro at once, at today's price of Pro, the difference charged now (rule 11).</summary>
    public async Task<bool> UpgradeAsync(CancellationToken cancellationToken = default)
    {
        if (!IsOwner || await RunningAsync(cancellationToken).ConfigureAwait(false) is not { Plan: Plan.Essential, CancelsAt: null } subscription)
        {
            return false;
        }

        var settings = await catalog.ReadAsync(cancellationToken).ConfigureAwait(false);
        await ChangeAsync(subscription, subscription.Billed with { Plan = Plan.Pro, MonthlyPrice = settings.ProPrice }, Proration.ChargeNow, cancellationToken).ConfigureAwait(false);
        (subscription.Plan, subscription.MonthlyPrice) = (Plan.Pro, settings.ProPrice);
        (await db.Organizations.SingleAsync(cancellationToken).ConfigureAwait(false)).Plan = Plan.Pro;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>Pro to Essential at the end of the period, nothing paid back: the provider bills Essential from the next payment (rule 11).</summary>
    public async Task<bool> DowngradeAsync(CancellationToken cancellationToken = default)
    {
        if (!IsOwner || await RunningAsync(cancellationToken).ConfigureAwait(false) is not { Plan: Plan.Pro, NextPlan: null, CancelsAt: null } subscription)
        {
            return false;
        }

        var settings = await catalog.ReadAsync(cancellationToken).ConfigureAwait(false);
        await ChangeAsync(subscription, subscription.Billed with { Plan = Plan.Essential, MonthlyPrice = settings.EssentialPrice }, Proration.None, cancellationToken).ConfigureAwait(false);
        (subscription.NextPlan, subscription.NextPrice) = (Plan.Essential, settings.EssentialPrice);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>« Garder Pro »: the move to Essential is called off, Pro kept at its price.</summary>
    public async Task<bool> KeepAsync(CancellationToken cancellationToken = default)
    {
        if (!IsOwner || await RunningAsync(cancellationToken).ConfigureAwait(false) is not { NextPlan: not null } subscription)
        {
            return false;
        }

        (subscription.NextPlan, subscription.NextPrice) = (null, null);
        await ChangeAsync(subscription, subscription.Billed, Proration.None, cancellationToken).ConfigureAwait(false);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>« Reprendre l'abonnement » before a cancellation comes to its end (rule 14).</summary>
    public async Task<bool> ResumeAsync(CancellationToken cancellationToken = default)
    {
        if (!IsOwner || await RunningAsync(cancellationToken).ConfigureAwait(false) is not { CancelsAt: not null } subscription)
        {
            return false;
        }

        await provider.ResumeAsync(subscription.ProviderId, cancellationToken).ConfigureAwait(false);
        if (await provider.ReadAsync(subscription.ProviderId, cancellationToken).ConfigureAwait(false) is { } snapshot)
        {
            await sync.ApplyAsync(snapshot, cancellationToken).ConfigureAwait(false);
        }

        return true;
    }

    /// <summary>Back from the payment page: the subscription the provider holds for the organization, when its notice is late.</summary>
    public async Task<bool> PaidAsync(CancellationToken cancellationToken = default) =>
        await db.Subscriptions.AnyAsync(s => s.State != SubscriptionState.Ended, cancellationToken).ConfigureAwait(false);

    private async Task ChangeAsync(Subscription subscription, BilledTerms billed, Proration proration, CancellationToken cancellationToken)
    {
        var line = await catalog.LineAsync(billed, subscription.Period, cancellationToken).ConfigureAwait(false);
        await provider.ChangeAsync(subscription.ProviderId, line, proration, cancellationToken).ConfigureAwait(false);
    }

    private Task<Subscription?> RunningAsync(CancellationToken cancellationToken) =>
        db.Subscriptions.SingleOrDefaultAsync(s => s.State != SubscriptionState.Ended, cancellationToken);

    private async Task<int> ScreensAsync(Guid organizationId, CancellationToken cancellationToken) =>
        (await screens.CountAsync([organizationId], cancellationToken).ConfigureAwait(false)).GetValueOrDefault(organizationId);

    private SubscriptionView View(Subscription subscription, BillingSettings settings)
    {
        var billed = subscription.Billed;
        var share = Share(subscription, settings);
        var upgrade = Math.Max(0, Math.Round((settings.ProPrice - subscription.MonthlyPrice) * subscription.Screens * share, 2, MidpointRounding.AwayFromZero));
        return new SubscriptionView(
            subscription.Plan, subscription.Period, subscription.MonthlyPrice, subscription.Screens,
            subscription.Paid.Amount(subscription.Period, settings.AnnualFreeMonths), subscription.PeriodEnd, subscription.Trialing,
            subscription.Card, subscription.State, subscription.CancelsAt, subscription.NextPlan,
            billed == subscription.Paid ? null : billed.Amount(subscription.Period, settings.AnnualFreeMonths), upgrade,
            new StorageView(
                subscription.StorageGigabytes, subscription.StoragePrice, subscription.NextStorageGigabytes, billed.StoragePrice, subscription.SellsStorage),
            share);
    }

    /// <summary>What one franc per month costs for the days left of the period (rules 11 and 21), nothing during the trial.</summary>
    private decimal Share(Subscription subscription, BillingSettings settings)
    {
        if (subscription.Trialing || subscription.PeriodStart is not { } start || subscription.PeriodEnd is not { } end || end <= start)
        {
            return 0;
        }

        return Subscription.PeriodPrice(1, subscription.Period, settings.AnnualFreeMonths) * Math.Clamp((decimal)((end - clock.GetUtcNow()) / (end - start)), 0, 1);
    }
}
