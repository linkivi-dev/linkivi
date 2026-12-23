using Linkivi.Integrations.Contracts;
using Linkivi.Organizations.Billing;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Organizations.Console;

/// <summary>What « Accueil » of the console shows (administration.md, rules 39 to 42).</summary>
public sealed record ConsoleHome(DateTimeOffset Now, IReadOnlyList<ClientRow> Clients, IReadOnlyList<HomeTodo> Todos, HomeRevenue Revenue)
{
    public const int LatestCount = 5;

    /// <summary>The clients whose screens play: neither at the end of an offer nor suspended.</summary>
    public IReadOnlyList<ClientRow> Running => field ??= [.. Clients.Where(c => !c.Offer.Suspended)];

    public IReadOnlyList<ClientRow> Trials => field ??= [.. Running.Where(c => c.Offer.Plan == Plan.Free)];

    public IReadOnlyList<ClientRow> Latest => field ??= [.. Clients.OrderByDescending(c => c.CreatedAt).Take(LatestCount)];
}

/// <summary>Reads the home page of the console, for the Linkivi team only.</summary>
internal sealed class HomeReader(OrganizationsDbContext db, ClientReader clients, BillingCatalog catalog, IPaymentKeys payment, PlatformAccess access, TimeProvider clock)
{
    public async Task<ConsoleHome> ReadAsync(CancellationToken cancellationToken = default)
    {
        access.Demand();
        var now = clock.GetUtcNow();
        var rows = await clients.ListAsync(cancellationToken).ConfigureAwait(false);
        var subscriptions = await db.Subscriptions.IgnoreQueryFilters().AsNoTracking().Where(s => s.State != SubscriptionState.Ended)
            .ToDictionaryAsync(s => s.OrganizationId, cancellationToken).ConfigureAwait(false);
        var invited = await db.Invitations.IgnoreQueryFilters().Where(i => i.Role == MemberRole.Owner && i.Status == InvitationStatus.Pending)
            .GroupBy(i => i.OrganizationId).Select(g => new { g.Key, Sent = g.Max(i => i.CreatedAt) })
            .ToDictionaryAsync(i => i.Key, i => i.Sent, cancellationToken).ConfigureAwait(false);
        var settings = await catalog.ReadAsync(cancellationToken).ConfigureAwait(false);
        var keys = await payment.GetAsync(cancellationToken).ConfigureAwait(false);
        return new ConsoleHome(now, rows, HomeTodos.Of(rows, subscriptions, invited, now), HomeTodos.Revenue(subscriptions.Values, settings.AnnualFreeMonths, keys?.Live));
    }
}
