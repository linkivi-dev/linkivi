using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations.Billing;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Organizations;

/// <summary>An organization put on an offer, and small limits set for every offer, so that a test needs no heavy file.</summary>
internal static class OfferLimitSteps
{
    public const long Gigabyte = 1024L * 1024 * 1024;

    public static Task OnPlanAsync(AccountsHost host, Guid organization, Plan plan) =>
        InAsync(host, organization, db => db.Organizations.ExecuteUpdateAsync(
            o => o.SetProperty(x => x.Plan, plan).SetProperty(x => x.FreeEndsAt, plan == Plan.Free ? DateTimeOffset.UtcNow.AddDays(5) : null),
            TestContext.Current.CancellationToken));

    /// <summary>Limits the team could not set as low (0 minutes), next to those of the higher offers.</summary>
    public static Task LimitsAsync(AccountsHost host, Guid organization, PlanLimits? trial = null, PlanLimits? essential = null, PlanLimits? pro = null) =>
        InAsync(host, organization, async db =>
        {
            var settings = await db.BillingSettings.SingleOrDefaultAsync(TestContext.Current.CancellationToken);
            if (settings is null)
            {
                db.BillingSettings.Add(settings = new BillingSettings());
            }

            settings.Trial = trial ?? settings.Trial;
            settings.Essential = essential ?? settings.Essential;
            settings.Pro = pro ?? settings.Pro;
            return await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });
}
