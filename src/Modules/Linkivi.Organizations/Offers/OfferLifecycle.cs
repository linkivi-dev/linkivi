using Linkivi.Accounts.Contracts;
using Linkivi.Modularity;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Linkivi.Organizations.Offers;

/// <summary>
/// What happens with time to an organization in Free (facturation.md, rule 4; ADR 0033): suspended once Free has ended, reminded
/// 7 days then 1 day before its data is erased, erased 30 days after the end of Free. An organization given a paid offer meanwhile
/// is reactivated, never erased. The welcome and the reminders of the trial and of the payments follow (<see cref="OfferMails"/>). Each step may run twice, on two servers at once, without doing anything twice.
/// </summary>
internal static partial class OfferLifecycle
{
    /// <summary>The days before the erasure when the owner gets a reminder.</summary>
    public static readonly int[] ReminderDays = [7, 1];

    public static async Task RunAsync(IServiceProvider services, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        await ReactivatePaidAsync(services, cancellationToken).ConfigureAwait(false);
        await SuspendEndedFreeAsync(services, now, cancellationToken).ConfigureAwait(false);
        await RemindAsync(services, now, cancellationToken).ConfigureAwait(false);
        await EraseAsync(services, now, cancellationToken).ConfigureAwait(false);
        await Billing.BillingLifecycle.RunAsync(services, now, cancellationToken).ConfigureAwait(false);
        await OfferMails.RunAsync(services, now, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Paying an offer reactivates the organization at once (rule 4), however the offer was changed.</summary>
    private static Task<int> ReactivatePaidAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<OrganizationsDbContext>().Organizations.IgnoreQueryFilters()
            .Where(o => o.Plan != Plan.Free && o.Suspension == Suspension.FreeEnded)
            .ExecuteUpdateAsync(
                o => o.SetProperty(x => x.Suspension, Suspension.None).SetProperty(x => x.SuspendedAt, (DateTimeOffset?)null).SetProperty(x => x.RemindersSent, 0),
                cancellationToken);

    private static Task<int> SuspendEndedFreeAsync(IServiceProvider services, DateTimeOffset now, CancellationToken cancellationToken) =>
        services.GetRequiredService<OrganizationsDbContext>().Organizations.IgnoreQueryFilters()
            .Where(o => o.Plan == Plan.Free && o.Suspension == Suspension.None && o.FreeEndsAt <= now)
            .ExecuteUpdateAsync(
                o => o.SetProperty(x => x.Suspension, Suspension.FreeEnded).SetProperty(x => x.SuspendedAt, now).SetProperty(x => x.RemindersSent, 0),
                cancellationToken);

    /// <summary>The reminder is claimed in the database before it is sent: two servers never both send it.</summary>
    private static async Task RemindAsync(IServiceProvider services, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<OrganizationsDbContext>();
        var mailer = services.GetRequiredService<IOfferMailer>();
        var suspended = await EndedFree(db).Where(o => o.RemindersSent < ReminderDays.Length).AsNoTracking()
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var organization in suspended)
        {
            var erasedAt = organization.Offer.ErasedAt!.Value;
            var due = ReminderDays.Count(days => now >= erasedAt.AddDays(-days));
            if (due <= organization.RemindersSent
                || await EndedFree(db).Where(o => o.Id == organization.Id && o.RemindersSent < due)
                    .ExecuteUpdateAsync(o => o.SetProperty(x => x.RemindersSent, due), cancellationToken).ConfigureAwait(false) == 0)
            {
                continue;
            }

            try
            {
                if (await OwnerOfAsync(db, organization.Id, cancellationToken).ConfigureAwait(false) is { } owner)
                {
                    await mailer.SendErasureReminderAsync(new ErasureReminder(owner, organization.Name, erasedAt, organization.TimeZone), cancellationToken).ConfigureAwait(false);
                }
            }
            catch (Exception failure) when (failure is not OperationCanceledException)
            {
                ReminderFailed(services.GetRequiredService<ILogger<OfferWorker>>(), failure, organization.Id);
            }
        }
    }

    /// <summary>The clients whose data has been kept long enough; one cut short is taken up again at the next run.</summary>
    private static async Task EraseAsync(IServiceProvider services, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<OrganizationsDbContext>();
        var limit = now.AddDays(-OfferStatus.KeptDays);
        var ended = await EndedFree(db).Where(o => o.SuspendedAt <= limit).Select(o => o.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var organization in ended)
        {
            if (!await EndedFree(db).AnyAsync(o => o.Id == organization && o.SuspendedAt <= limit, cancellationToken).ConfigureAwait(false))
            {
                continue;
            }

            await EraseOneAsync(services, organization, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Erases a client for good: its accounts first, then what every module keeps, the organization last, so that an erasure cut
    /// short is taken up again. Used at the end of the kept days and by « Supprimer le client » (administration.md, rule 23).
    /// </summary>
    public static async Task EraseOneAsync(IServiceProvider services, Guid organization, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        var db = services.GetRequiredService<OrganizationsDbContext>();
        var directory = services.GetRequiredService<IAccountDirectory>();
        var accounts = await db.Memberships.IgnoreQueryFilters().Where(m => m.OrganizationId == organization)
            .Select(m => m.AccountId).ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var account in accounts)
        {
            await directory.DeleteAsync(account, cancellationToken).ConfigureAwait(false);
        }

        foreach (var eraser in services.GetServices<IOrganizationDataEraser>())
        {
            await eraser.EraseAsync(organization, cancellationToken).ConfigureAwait(false);
        }

        await db.Organizations.IgnoreQueryFilters().Where(o => o.Id == organization).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The erasure reminder of {Organization} was not sent.")]
    private static partial void ReminderFailed(ILogger logger, Exception failure, Guid organization);

    /// <summary>Suspended at the end of Free or of a subscription: reminded, then erased (rules 4, 13 and 14).</summary>
    private static IQueryable<Organization> EndedFree(OrganizationsDbContext db) =>
        db.Organizations.IgnoreQueryFilters()
            .Where(o => o.Plan == Plan.Free && o.Suspension == Suspension.FreeEnded || o.Suspension == Suspension.PaymentEnded);

    private static Task<Guid?> OwnerOfAsync(OrganizationsDbContext db, Guid organizationId, CancellationToken cancellationToken) =>
        db.Memberships.IgnoreQueryFilters()
            .Where(m => m.OrganizationId == organizationId && m.Role == MemberRole.Owner)
            .Select(m => (Guid?)m.AccountId)
            .SingleOrDefaultAsync(cancellationToken);
}
