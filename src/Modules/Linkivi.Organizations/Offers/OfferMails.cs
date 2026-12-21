using Linkivi.Accounts.Contracts;
using Linkivi.Organizations.Billing;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Linkivi.Organizations.Offers;

/// <summary>
/// The e-mails sent with time to the owner (comptes.md, rule 27; facturation.md, rules 17 and 18): the welcome once the owner's address is
/// verified, the trial ending soon, the card charged soon. Each is claimed in the database before it is sent, so that it goes once only,
/// even when the server restarts or two servers run at once. A failed send is logged and not tried again.
/// </summary>
internal static partial class OfferMails
{
    /// <summary>The days before the end of the trial when the owner is reminded.</summary>
    public static readonly int[] TrialDays = [2, 1];

    /// <summary>The days before a monthly payment when the owner is reminded.</summary>
    public static readonly int[] MonthlyDays = [7];

    /// <summary>The days before a yearly payment when the owner is reminded.</summary>
    public static readonly int[] YearlyDays = [30, 7];

    public static async Task RunAsync(IServiceProvider services, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await WelcomeAsync(services, now, cancellationToken).ConfigureAwait(false);
        await TrialEndingAsync(services, now, cancellationToken).ConfigureAwait(false);
        await RenewalAsync(services, now, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Once per organization, as soon as its owner can sign in: after the address is verified, or when the invited owner of a new client
    /// has joined. A member invited later is never welcomed: the invitation is enough. A suspended organization is marked, not welcomed.
    /// </summary>
    private static async Task WelcomeAsync(IServiceProvider services, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<OrganizationsDbContext>();
        var waiting = await (
                from organization in db.Organizations.IgnoreQueryFilters()
                join owner in db.Memberships.IgnoreQueryFilters() on organization.Id equals owner.OrganizationId
                where organization.WelcomedAt == null && owner.Role == MemberRole.Owner
                select new { organization.Id, organization.Name, organization.Plan, organization.FreeEndsAt, organization.Suspension, organization.TimeZone, Owner = owner.AccountId })
            .AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        if (waiting.Count == 0)
        {
            return;
        }

        var verified = await services.GetRequiredService<IAccountDirectory>().VerifiedAsync(waiting.Select(w => w.Owner), cancellationToken).ConfigureAwait(false);
        foreach (var organization in waiting.Where(w => verified.Contains(w.Owner)))
        {
            if (await db.Organizations.IgnoreQueryFilters().Where(o => o.Id == organization.Id && o.WelcomedAt == null)
                    .ExecuteUpdateAsync(o => o.SetProperty(x => x.WelcomedAt, now), cancellationToken).ConfigureAwait(false) == 0
                || organization.Suspension != Suspension.None)
            {
                continue;
            }

            await SendAsync(
                services, organization.Id, "welcome",
                mailer => mailer.SendWelcomeAsync(
                    new WelcomeMail(organization.Owner, organization.Name, organization.Plan, organization.Plan == Plan.Free ? organization.FreeEndsAt : null, organization.TimeZone),
                    cancellationToken)).ConfigureAwait(false);
        }
    }

    /// <summary>2 days then 1 day before the end of the trial, after the welcome. A trial given a new end is reminded again for it.</summary>
    private static async Task TrialEndingAsync(IServiceProvider services, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<OrganizationsDbContext>();
        var soon = now.AddDays(TrialDays.Max());
        var trials = await db.Organizations.IgnoreQueryFilters()
            .Where(o => o.Plan == Plan.Free && o.Suspension == Suspension.None && o.WelcomedAt != null && o.FreeEndsAt > now && o.FreeEndsAt <= soon)
            .AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var organization in trials)
        {
            var end = organization.FreeEndsAt!.Value;
            var due = Due(TrialDays, end, now);
            var sent = organization.TrialRemindedEnd == end ? organization.TrialRemindersSent : 0;
            if (due <= sent
                || await db.Organizations.IgnoreQueryFilters()
                    .Where(o => o.Id == organization.Id && o.Plan == Plan.Free && o.FreeEndsAt == end && (o.TrialRemindedEnd != end || o.TrialRemindersSent < due))
                    .ExecuteUpdateAsync(o => o.SetProperty(x => x.TrialRemindedEnd, end).SetProperty(x => x.TrialRemindersSent, due), cancellationToken)
                    .ConfigureAwait(false) == 0
                || await OwnerOfAsync(db, organization.Id, cancellationToken).ConfigureAwait(false) is not { } owner)
            {
                continue;
            }

            await SendAsync(
                services, organization.Id, "trial",
                mailer => mailer.SendTrialEndingAsync(new TrialEndingReminder(owner, organization.Name, end, organization.TimeZone), cancellationToken)).ConfigureAwait(false);
        }
    }

    /// <summary>7 days before each payment by card, and 30 days before a yearly one; not once the subscription is cancelled or a payment failed.</summary>
    private static async Task RenewalAsync(IServiceProvider services, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<OrganizationsDbContext>();
        var soon = now.AddDays(YearlyDays.Max());
        var subscriptions = await db.Subscriptions.IgnoreQueryFilters()
            .Where(s => s.State == SubscriptionState.Active && s.CancelsAt == null && s.PeriodEnd > now && s.PeriodEnd <= soon)
            .AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        if (subscriptions.Count == 0)
        {
            return;
        }

        var settings = await services.GetRequiredService<BillingCatalog>().ReadAsync(cancellationToken).ConfigureAwait(false);
        foreach (var subscription in subscriptions)
        {
            var end = subscription.PeriodEnd!.Value;
            var due = Due(subscription.Period == BillingPeriod.Yearly ? YearlyDays : MonthlyDays, end, now);
            var sent = subscription.RenewalRemindedEnd == end ? subscription.RenewalRemindersSent : 0;
            if (due <= sent
                || await db.Subscriptions.IgnoreQueryFilters()
                    .Where(s => s.Id == subscription.Id && s.PeriodEnd == end && (s.RenewalRemindedEnd != end || s.RenewalRemindersSent < due))
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.RenewalRemindedEnd, end).SetProperty(x => x.RenewalRemindersSent, due), cancellationToken)
                    .ConfigureAwait(false) == 0
                || await db.Organizations.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(o => o.Id == subscription.OrganizationId, cancellationToken)
                    .ConfigureAwait(false) is not { } organization
                || await OwnerOfAsync(db, organization.Id, cancellationToken).ConfigureAwait(false) is not { } owner)
            {
                continue;
            }

            await SendAsync(services, organization.Id, "renewal", mailer => mailer.SendRenewalReminderAsync(Renewal(subscription, settings, organization, owner), cancellationToken))
                .ConfigureAwait(false);
        }
    }

    /// <summary>A move to Essential waiting for the end of the period is what the coming payment pays (rule 11).</summary>
    internal static RenewalReminder Renewal(Subscription subscription, BillingSettings settings, Organization organization, Guid owner)
    {
        var amount = Subscription.PeriodPrice(subscription.NextPrice ?? subscription.MonthlyPrice, subscription.Period, settings.AnnualFreeMonths) * subscription.Screens;
        return new RenewalReminder(
            owner, organization.Name, subscription.NextPlan ?? subscription.Plan, subscription.Period == BillingPeriod.Yearly, subscription.Screens,
            amount, BillingSettings.WithVat(amount), subscription.PeriodEnd!.Value, subscription.Trialing, subscription.Card, organization.TimeZone);
    }

    /// <summary>How many of the reminders are due at <paramref name="now"/>: only the last one is sent when several fall due at once.</summary>
    internal static int Due(int[] days, DateTimeOffset end, DateTimeOffset now) => days.Count(d => now >= end.AddDays(-d));

    private static async Task SendAsync(IServiceProvider services, Guid organization, string mail, Func<IOfferMailer, Task> send)
    {
        try
        {
            await send(services.GetRequiredService<IOfferMailer>()).ConfigureAwait(false);
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            MailFailed(services.GetRequiredService<ILogger<OfferWorker>>(), failure, mail, organization);
        }
    }

    private static Task<Guid?> OwnerOfAsync(OrganizationsDbContext db, Guid organizationId, CancellationToken cancellationToken) =>
        db.Memberships.IgnoreQueryFilters()
            .Where(m => m.OrganizationId == organizationId && m.Role == MemberRole.Owner)
            .Select(m => (Guid?)m.AccountId)
            .SingleOrDefaultAsync(cancellationToken);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The {Mail} e-mail of {Organization} was not sent.")]
    private static partial void MailFailed(ILogger logger, Exception failure, string mail, Guid organization);
}
