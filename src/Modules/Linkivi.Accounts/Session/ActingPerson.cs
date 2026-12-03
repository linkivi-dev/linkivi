using Linkivi.Accounts.Contracts;
using Linkivi.Accounts.Data;
using Linkivi.Modularity;
using Linkivi.Organizations.Contracts;
using Microsoft.AspNetCore.Identity;

namespace Linkivi.Accounts.Session;

internal sealed class ActingPerson(
    UserManager<Account> users, IOrganizationDirectory organizations, SignedInPerson person, CurrentOrganization current) : IActingPerson
{
    public async Task<bool> EnterAsync(Guid accountId, Guid organizationId, CancellationToken cancellationToken = default)
    {
        if (person.Account is not null)
        {
            throw new InvalidOperationException("Someone already acts in this scope.");
        }

        if (await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false) is not { } account
            || await organizations.MembershipAsync(accountId, cancellationToken).ConfigureAwait(false) is not { IsActive: true } membership
            || membership.OrganizationId != organizationId)
        {
            return false;
        }

        person.Account = new AccountSummary(account.Id, account.DisplayName, account.Email!, account.Language, account.Theme);
        person.Organization = membership;
        current.Enter(organizationId);
        return true;
    }
}
