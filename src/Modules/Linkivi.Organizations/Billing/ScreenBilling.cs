using Linkivi.Accounts.Contracts;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Organizations.Billing;

/// <summary>What « Connecter un écran » tells the owner of a company paying by card (facturation.md, rule 12).</summary>
internal sealed class ScreenBilling(OrganizationsDbContext db, ISignedInPerson person) : IScreenBilling
{
    public async Task<decimal?> ScreenPriceAsync(CancellationToken cancellationToken = default) =>
        person.Organization is { Role: MemberRole.Owner }
            ? await db.Subscriptions.Where(s => s.State != SubscriptionState.Ended).Select(s => (decimal?)(s.NextPrice ?? s.MonthlyPrice))
                .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false)
            : null;
}

/// <summary>The subscriptions paid by card that still run, in every company (facturation.md, rule 16).</summary>
internal sealed class CardSubscriptions(OrganizationsDbContext db) : ICardSubscriptions
{
    public Task<int> RunningAsync(CancellationToken cancellationToken = default) =>
        db.Subscriptions.IgnoreQueryFilters().CountAsync(s => s.State != SubscriptionState.Ended, cancellationToken);
}
