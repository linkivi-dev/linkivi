using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Organizations.Billing;

/// <summary>
/// Copies a subscription as the provider has it into Linkivi, and sets the offer of its organization (ADR 0038; facturation.md, rules 8 to 14).
/// Applying the same snapshot twice changes nothing more.
/// </summary>
internal sealed class SubscriptionSync(OrganizationsDbContext db, TimeProvider clock)
{
    public async Task ApplyAsync(SubscriptionSnapshot snapshot, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (snapshot.Status == ProviderStatus.Incomplete || snapshot.Plan is not (Plan.Essential or Plan.Pro)
            || await db.Organizations.IgnoreQueryFilters().SingleOrDefaultAsync(o => o.Id == snapshot.OrganizationId, cancellationToken).ConfigureAwait(false)
                is not { } organization)
        {
            return;
        }

        var now = clock.GetUtcNow();
        var subscription = await db.Subscriptions.IgnoreQueryFilters()
            .SingleOrDefaultAsync(s => s.OrganizationId == organization.Id, cancellationToken).ConfigureAwait(false);
        if (subscription is null)
        {
            subscription = new Subscription { OrganizationId = organization.Id, CustomerId = snapshot.CustomerId, ProviderId = snapshot.ProviderId };
            db.Subscriptions.Add(subscription);
        }
        else if (subscription.ProviderId != snapshot.ProviderId)
        {
            if (subscription.State != SubscriptionState.Ended && snapshot.Status == ProviderStatus.Ended)
            {
                return;
            }

            (subscription.ProviderId, subscription.CustomerId, subscription.NextPlan, subscription.NextPrice) = (snapshot.ProviderId, snapshot.CustomerId, null, null);
            (subscription.NextStorageGigabytes, subscription.NextStoragePrice) = (null, null);
        }

        Copy(subscription, snapshot, now);
        if (snapshot.Status == ProviderStatus.Ended)
        {
            End(organization, now);
        }
        else
        {
            Pay(organization, subscription);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static void Copy(Subscription subscription, SubscriptionSnapshot snapshot, DateTimeOffset now)
    {
        // The provider already bills what waits for the end of the period; a new period means that it has come.
        var samePeriod = subscription.PeriodEnd is not { } end || snapshot.PeriodEnd is not { } snapshotEnd || snapshotEnd <= end;
        if (!(samePeriod && subscription.NextStorageGigabytes is { } less && snapshot.StorageGigabytes == less && subscription.StorageGigabytes != less))
        {
            (subscription.StorageGigabytes, subscription.StoragePrice) = (snapshot.StorageGigabytes, snapshot.StoragePrice);
            (subscription.NextStorageGigabytes, subscription.NextStoragePrice) = (null, null);
        }

        if (!(samePeriod && subscription.NextPlan is { } next && snapshot.Plan == next && subscription.Plan != next))
        {
            (subscription.Plan, subscription.MonthlyPrice, subscription.NextPlan, subscription.NextPrice) = (snapshot.Plan, snapshot.MonthlyPrice, null, null);
        }

        subscription.CustomerId = snapshot.CustomerId;
        subscription.Period = snapshot.Period;
        subscription.Screens = snapshot.Screens;
        subscription.PeriodStart = snapshot.PeriodStart;
        subscription.PeriodEnd = snapshot.PeriodEnd;
        subscription.Trialing = snapshot.Status == ProviderStatus.Trialing;
        subscription.CancelsAt = snapshot.Status == ProviderStatus.Ended ? null : snapshot.CancelsAt;
        subscription.Card = snapshot.Card ?? subscription.Card;
        subscription.State = snapshot.Status switch
        {
            ProviderStatus.PastDue => SubscriptionState.PastDue,
            ProviderStatus.Ended => SubscriptionState.Ended,
            _ => SubscriptionState.Active,
        };
        subscription.PaymentFailedAt = subscription.State == SubscriptionState.PastDue ? subscription.PaymentFailedAt ?? now : null;
        subscription.UpdatedAt = now;
    }

    /// <summary>A paid offer has no end; a company suspended at the end of Free, or of a subscription now paid, is reactivated (rules 8 and 13).</summary>
    private static void Pay(Organization organization, Subscription subscription)
    {
        organization.Plan = subscription.Plan;
        organization.FreeEndsAt = null;
        if (organization.Suspension == Suspension.FreeEnded
            || organization.Suspension == Suspension.PaymentEnded && subscription.State == SubscriptionState.Active)
        {
            Reactivate(organization);
        }
    }

    /// <summary>The subscription ended (rules 13 and 14): suspended, data kept 30 days. Never over a suspension by the team.</summary>
    public static void End(Organization organization, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(organization);
        if (organization.Suspension == Suspension.None)
        {
            (organization.Suspension, organization.SuspendedAt, organization.RemindersSent) = (Suspension.PaymentEnded, now, 0);
        }
    }

    private static void Reactivate(Organization organization) =>
        (organization.Suspension, organization.SuspendedAt, organization.RemindersSent) = (Suspension.None, null, 0);
}
