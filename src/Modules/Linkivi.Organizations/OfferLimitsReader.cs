using Linkivi.Accounts.Contracts;
using Linkivi.Organizations.Billing;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Organizations;

/// <summary>The limits of the offers and of the current organization (facturation.md, rules 19 to 24; ADR 0042).</summary>
internal sealed class OfferLimitsReader(
    OrganizationsDbContext db, ISignedInPerson person, IOrganizationDirectory organizations, IAccountDirectory accounts) : IOfferLimits
{
    private const string OfferPage = "/organization/offer";

    public async Task<OfferLimits?> CurrentAsync(CancellationToken cancellationToken = default)
    {
        var current = await db.Organizations.AsNoTracking()
            .Select(o => new
            {
                o.Plan,
                Extra = o.GivenStorageGigabytes + db.Subscriptions
                    .Where(s => s.OrganizationId == o.Id && s.State != SubscriptionState.Ended).Select(s => s.StorageGigabytes).FirstOrDefault(),
            })
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (current is null)
        {
            return null;
        }

        var settings = await SettingsAsync(cancellationToken).ConfigureAwait(false);
        return settings.LimitsOf(current.Plan) is { } limits ? Of(current.Plan, limits, current.Extra) : new OfferLimits(current.Plan, null, null, null);
    }

    public async Task<IReadOnlyList<OfferLimits>> OffersAsync(CancellationToken cancellationToken = default)
    {
        var settings = await SettingsAsync(cancellationToken).ConfigureAwait(false);
        return [.. new[] { Plan.Free, Plan.Essential, Plan.Pro }.Select(plan => Of(plan, settings.LimitsOf(plan)!, 0))];
    }

    public async Task<OfferBuyer> BuyerAsync(CancellationToken cancellationToken = default)
    {
        if (person.Organization is not { } membership)
        {
            return new OfferBuyer(false, null, null, null);
        }

        if (membership.Role != MemberRole.Owner)
        {
            var owner = await organizations.OwnerAsync(membership.OrganizationId, cancellationToken).ConfigureAwait(false) is { } id
                ? (await accounts.FindAsync([id], cancellationToken).ConfigureAwait(false)).GetValueOrDefault(id)
                : null;
            return new OfferBuyer(false, owner?.DisplayName, null, null);
        }

        var plan = await db.Organizations.Select(o => o.Plan).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        var subscription = await db.Subscriptions.AsNoTracking().SingleOrDefaultAsync(s => s.State != SubscriptionState.Ended, cancellationToken)
            .ConfigureAwait(false);
        return new OfferBuyer(true, null,
            plan switch
            {
                Plan.Free => OfferPage + "?choose=1",
                Plan.Essential => OfferPage + (subscription is null ? "?choose=1" : subscription.CancelsAt is null ? "?upgrade=1" : ""),
                _ => null,
            },
            plan switch
            {
                Plan.Free => OfferPage + "?choose=1",
                Plan.OnPremise => null,
                _ => OfferPage + (subscription?.SellsStorage == true ? "?storage=1" : ""),
            });
    }

    private async Task<BillingSettings> SettingsAsync(CancellationToken cancellationToken) =>
        await db.BillingSettings.AsNoTracking().SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) ?? new BillingSettings();

    private static OfferLimits Of(Plan plan, PlanLimits limits, int extraGigabytes) =>
        new(plan, limits.VideoBytes, limits.VideoSeconds, PlanLimits.Bytes(limits.StorageGigabytes + extraGigabytes));
}
