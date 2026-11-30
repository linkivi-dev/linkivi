using Linkivi.Accounts.Contracts;
using Linkivi.Accounts.Data;
using Microsoft.AspNetCore.Identity;

namespace Linkivi.Accounts;

internal sealed class PasswordConfirmation(UserManager<Account> users) : IPasswordConfirmation
{
    public async Task<PasswordCheck> CheckAsync(Guid accountId, string? password, CancellationToken cancellationToken = default)
    {
        if (await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false) is not { } account)
        {
            return PasswordCheck.Wrong;
        }

        if (await users.IsLockedOutAsync(account).ConfigureAwait(false))
        {
            return PasswordCheck.LockedOut;
        }

        if (!string.IsNullOrEmpty(password) && await users.CheckPasswordAsync(account, password).ConfigureAwait(false))
        {
            await users.ResetAccessFailedCountAsync(account).ConfigureAwait(false);
            return PasswordCheck.Correct;
        }

        await users.AccessFailedAsync(account).ConfigureAwait(false);
        return await users.IsLockedOutAsync(account).ConfigureAwait(false) ? PasswordCheck.LockedOut : PasswordCheck.Wrong;
    }
}
