using Linkivi.Organizations.Contracts;
using Linkivi.Screens.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Linkivi.Organizations.Billing;

/// <summary>
/// What happens with time to the card subscriptions (ADR 0038; facturation.md, rules 11 to 13), run with the offers every five minutes:
/// a refused payment left 14 days suspends the company, a move to Essential happens at the end of the period, and the screens billed
/// follow the screens connected.
/// </summary>
internal static class BillingLifecycle
{
    public static async Task RunAsync(IServiceProvider services, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        var db = services.GetRequiredService<OrganizationsDbContext>();
        await SuspendUnpaidAsync(db, now, cancellationToken).ConfigureAwait(false);
        await MoveDownAsync(db, now, cancellationToken).ConfigureAwait(false);
        if (await services.GetRequiredService<IPaymentProvider>().ReadyAsync(cancellationToken).ConfigureAwait(false))
        {
            await CountScreensAsync(services, db, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task SuspendUnpaidAsync(OrganizationsDbContext db, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var limit = now.AddDays(-OfferStatus.PaymentGraceDays);
        var unpaid = await db.Subscriptions.IgnoreQueryFilters()
            .Where(s => s.State == SubscriptionState.PastDue && s.PaymentFailedAt <= limit).Select(s => s.OrganizationId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var organization in await db.Organizations.IgnoreQueryFilters().Where(o => unpaid.Contains(o.Id) && o.Suspension == Suspension.None)
            .ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            SubscriptionSync.End(organization, now);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task MoveDownAsync(OrganizationsDbContext db, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var due = await db.Subscriptions.IgnoreQueryFilters()
            .Where(s => s.NextPlan != null && s.PeriodEnd <= now && s.State != SubscriptionState.Ended)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var subscription in due)
        {
            (subscription.Plan, subscription.MonthlyPrice) = (subscription.NextPlan!.Value, subscription.NextPrice ?? subscription.MonthlyPrice);
            (subscription.NextPlan, subscription.NextPrice) = (null, null);
            await db.Organizations.IgnoreQueryFilters().Where(o => o.Id == subscription.OrganizationId)
                .ExecuteUpdateAsync(o => o.SetProperty(x => x.Plan, subscription.Plan), cancellationToken).ConfigureAwait(false);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>At least one screen is billed; more screens at once, prorated; fewer from the next payment (rule 12).</summary>
    private static async Task CountScreensAsync(IServiceProvider services, OrganizationsDbContext db, CancellationToken cancellationToken)
    {
        var running = await db.Subscriptions.IgnoreQueryFilters().Where(s => s.State != SubscriptionState.Ended && s.CancelsAt == null)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        if (running.Count == 0)
        {
            return;
        }

        var counts = await services.GetRequiredService<IScreenCount>().CountAsync([.. running.Select(s => s.OrganizationId)], cancellationToken).ConfigureAwait(false);
        var catalog = services.GetRequiredService<BillingCatalog>();
        var provider = services.GetRequiredService<IPaymentProvider>();
        foreach (var subscription in running)
        {
            var screens = Math.Max(1, counts.GetValueOrDefault(subscription.OrganizationId));
            if (screens == subscription.Screens)
            {
                continue;
            }

            var (plan, price) = (subscription.NextPlan ?? subscription.Plan, subscription.NextPrice ?? subscription.MonthlyPrice);
            var line = await catalog.LineAsync(plan, price, subscription.Period, screens, cancellationToken).ConfigureAwait(false);
            await provider.ChangeAsync(subscription.ProviderId, line, screens > subscription.Screens ? Proration.NextPayment : Proration.None, cancellationToken)
                .ConfigureAwait(false);
            subscription.Screens = screens;
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
