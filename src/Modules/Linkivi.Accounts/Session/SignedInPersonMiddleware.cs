using Linkivi.Accounts.Contracts;
using Linkivi.Accounts.Data;
using Linkivi.Modularity;
using Linkivi.Organizations.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Linkivi.Accounts.Session;

/// <summary>
/// Reads who is signed in and enters their organization: an account has one at most
/// (spec comptes.md, rule 12; ADR 0015).
/// </summary>
public static class SignedInPersonMiddleware
{
    public static IApplicationBuilder UseSignedInPerson(this IApplicationBuilder app) =>
        app.Use(async (http, next) =>
        {
            await ResolveAsync(http).ConfigureAwait(false);
            await next(http).ConfigureAwait(false);
        });

    private static async Task ResolveAsync(HttpContext http)
    {
        if (http.GetEndpoint()?.Metadata.GetMetadata<WithoutSignedInPerson>() is not null)
        {
            return;
        }

        var users = http.RequestServices.GetRequiredService<UserManager<Account>>();
        if (http.User.Identity?.IsAuthenticated != true
            || await users.GetUserAsync(http.User).ConfigureAwait(false) is not { } account)
        {
            return;
        }

        var person = http.RequestServices.GetRequiredService<SignedInPerson>();
        var membership = await http.RequestServices.GetRequiredService<IOrganizationDirectory>()
            .MembershipAsync(account.Id, http.RequestAborted).ConfigureAwait(false);
        person.Account = new AccountSummary(account.Id, account.DisplayName, account.Email!, account.Language, account.Theme, account.IsSuperAdmin);
        if (membership is null)
        {
            return;
        }

        if (!membership.IsActive || (membership.ReadOnly && !membership.Role.ManagesOrganization()))
        {
            person.Suspended = membership;
            return;
        }

        person.Organization = membership;
        http.RequestServices.GetRequiredService<CurrentOrganization>().Enter(membership.OrganizationId);
    }
}
