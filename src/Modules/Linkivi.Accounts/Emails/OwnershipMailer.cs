using Linkivi.Accounts.Contracts;
using Linkivi.Accounts.Data;
using Microsoft.AspNetCore.Identity;

namespace Linkivi.Accounts.Emails;

internal sealed class OwnershipMailer(UserManager<Account> users, AccountEmails emails, AccountLinks links) : IOwnershipMailer
{
    public async Task SendAsync(OwnershipMail mail, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(mail);
        if (await users.FindByIdAsync(mail.NewOwnerId.ToString()).ConfigureAwait(false) is { } account)
        {
            await emails.SendOwnershipAsync(account, mail, links.Page("/organization/settings"), cancellationToken).ConfigureAwait(false);
        }
    }
}
