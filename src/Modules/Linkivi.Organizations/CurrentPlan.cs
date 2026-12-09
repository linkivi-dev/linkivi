using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Linkivi.Organizations;

/// <summary>The offer of the current organization, read once per request (facturation.md, rule 1).</summary>
internal sealed class CurrentPlan(OrganizationsDbContext db) : IPlanLimits
{
    private PlanLimits? read;

    public async Task<PlanLimits> CurrentAsync(CancellationToken cancellationToken = default)
    {
        if (read is null)
        {
            var plans = await db.Organizations.AsNoTracking().Select(o => o.Plan).ToListAsync(cancellationToken).ConfigureAwait(false);
            read = PlanLimits.For(plans.Count == 1 ? plans[0] : Plan.Free);
        }

        return read;
    }
}

/// <summary>
/// The offer a new account starts with (facturation.md, rule 1): Free, unless the server's <c>Plans:NewAccounts</c> names another one.
/// </summary>
internal sealed class NewAccountPlan(IConfiguration configuration)
{
    public Plan Plan => Enum.TryParse<Plan>(configuration["Plans:NewAccounts"], ignoreCase: true, out var plan) ? plan : Plan.Free;
}
