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
/// Reads who is signed in and which organization they work in. A person with a single
/// organization enters it directly (spec comptes.md, rule 12).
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
        var memberships = await http.RequestServices.GetRequiredService<IOrganizationDirectory>()
            .ListMembershipsAsync(account.Id, http.RequestAborted).ConfigureAwait(false);
        var active = memberships.Where(m => m.IsActive).ToList();
        person.Account = new AccountSummary(account.Id, account.DisplayName, account.Email!, account.Language, account.Theme);
        person.Memberships = active;

        var chosen = OrganizationCookie.Read(http);
        person.Suspended = memberships.FirstOrDefault(m => m.OrganizationId == chosen && !m.IsActive)
            ?? (active.Count == 0 ? memberships.FirstOrDefault(m => !m.IsActive) : null);
        var organization = active.FirstOrDefault(m => m.OrganizationId == chosen)
            ?? (active.Count == 1 && person.Suspended is null ? active[0] : null);
        if (organization is null)
        {
            return;
        }

        person.Organization = organization;
        http.RequestServices.GetRequiredService<CurrentOrganization>().Enter(organization.OrganizationId);
        if (chosen != organization.OrganizationId)
        {
            OrganizationCookie.Write(http, organization.OrganizationId);
        }
    }
}
