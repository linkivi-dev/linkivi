using Linkivi.Organizations.Contracts;
using Microsoft.Extensions.Configuration;

namespace Linkivi.Organizations;

/// <summary>
/// The offer a new account starts with (facturation.md, rule 1): Free, unless the server's <c>Plans:NewAccounts</c> names another one.
/// </summary>
internal sealed class NewAccountPlan(IConfiguration configuration)
{
    public Plan Plan => Enum.TryParse<Plan>(configuration["Plans:NewAccounts"], ignoreCase: true, out var plan) ? plan : Plan.Free;
}
