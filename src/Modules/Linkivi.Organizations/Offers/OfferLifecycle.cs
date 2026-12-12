using Linkivi.Accounts.Contracts;
using Linkivi.Modularity;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Linkivi.Organizations.Offers;

/// <summary>
/// What happens with time to an organization in Free (facturation.md, rule 4; ADR 0033): suspended once Free has ended, reminded
/// 7 days then 1 day before its data is erased, erased 30 days after the end of Free.
/// </summary>
internal static class OfferLifecycle
{
    /// <summary>The days before the erasure when the owner gets a reminder.</summary>
    public static readonly int[] ReminderDays = [7, 1];

    public static async Task RunAsync(IServiceProvider services, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        await SuspendEndedFreeAsync(services, now, cancellationToken).ConfigureAwait(false);
        await RemindAsync(services, now, cancellationToken).ConfigureAwait(false);
        await EraseAsync(services, now, cancellationToken).ConfigureAwait(false);
    }

    private static Task<int> SuspendEndedFreeAsync(IServiceProvider services, DateTimeOffset now, CancellationToken cancellationToken) =>
        services.GetRequiredService<OrganizationsDbContext>().Organizations.IgnoreQueryFilters()
            .Where(o => o.Plan == Plan.Free && o.Suspension == Suspension.None && o.FreeEndsAt <= now)
            .ExecuteUpdateAsync(
                o => o.SetProperty(x => x.Suspension, Suspension.FreeEnded).SetProperty(x => x.SuspendedAt, now).SetProperty(x => x.RemindersSent, 0),
                cancellationToken);

    private static async Task RemindAsync(IServiceProvider services, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<OrganizationsDbContext>();
        var mailer = services.GetRequiredService<IOfferMailer>();
        var suspended = await db.Organizations.IgnoreQueryFilters()
            .Where(o => o.Suspension == Suspension.FreeEnded && o.RemindersSent < ReminderDays.Length)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var organization in suspended)
        {
            var erasedAt = organization.Offer.ErasedAt!.Value;
            var due = ReminderDays.Count(days => now >= erasedAt.AddDays(-days));
            if (due <= organization.RemindersSent)
            {
                continue;
            }

            organization.RemindersSent = due;
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            if (await OwnerOfAsync(db, organization.Id, cancellationToken).ConfigureAwait(false) is { } owner)
            {
                await mailer.SendErasureReminderAsync(new ErasureReminder(owner, organization.Name, erasedAt), cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private static async Task EraseAsync(IServiceProvider services, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<OrganizationsDbContext>();
        var limit = now.AddDays(-OfferStatus.KeptDays);
        var ended = await db.Organizations.IgnoreQueryFilters()
            .Where(o => o.Suspension == Suspension.FreeEnded && o.SuspendedAt <= limit)
            .Select(o => o.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var organization in ended)
        {
            var accounts = await db.Memberships.IgnoreQueryFilters().Where(m => m.OrganizationId == organization)
                .Select(m => m.AccountId).ToListAsync(cancellationToken).ConfigureAwait(false);
            foreach (var eraser in services.GetServices<IOrganizationDataEraser>())
            {
                await eraser.EraseAsync(organization, cancellationToken).ConfigureAwait(false);
            }

            await db.Organizations.IgnoreQueryFilters().Where(o => o.Id == organization).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
            var directory = services.GetRequiredService<IAccountDirectory>();
            foreach (var account in accounts)
            {
                await directory.DeleteAsync(account, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private static Task<Guid?> OwnerOfAsync(OrganizationsDbContext db, Guid organizationId, CancellationToken cancellationToken) =>
        db.Memberships.IgnoreQueryFilters()
            .Where(m => m.OrganizationId == organizationId && m.Role == MemberRole.Owner)
            .Select(m => (Guid?)m.AccountId)
            .SingleOrDefaultAsync(cancellationToken);
}
