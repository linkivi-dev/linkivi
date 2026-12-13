using Linkivi.Accounts.Data;
using Linkivi.Accounts.Emails;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace Linkivi.Accounts;

public enum PasswordOutcome { Done, InvalidLink, WrongPassword, Rejected }

/// <summary>Forgotten password and password change (spec comptes.md, rules 13 to 15).</summary>
public sealed partial class PasswordService(
    UserManager<Account> users,
    SignInManager<Account> signIn,
    AccountEmails emails,
    AccountLinks links,
    ILogger<PasswordService> logger)
{
    /// <summary>Sends a reset link when the address has an account; the caller answers the same either way.</summary>
    public async Task RequestResetAsync(string email, CancellationToken cancellationToken = default)
    {
        var account = await users.FindByEmailAsync(AccountService.NormalizeEmail(email)).ConfigureAwait(false);
        if (account is null)
        {
            return;
        }

        var code = await users.GeneratePasswordResetTokenAsync(account).ConfigureAwait(false);
        try
        {
            await emails.SendPasswordResetAsync(account, links.ResetPassword(account.Id, code), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogSendFailed(exception, account.Id);
        }
    }

    /// <summary>
    /// Sets the new password from a link. The link proves the address: the account is verified and
    /// unlocked, its other sessions end, and this one opens.
    /// </summary>
    public async Task<PasswordOutcome> ResetAsync(Guid accountId, string code, string newPassword)
    {
        var account = await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false);
        if (account is null)
        {
            return PasswordOutcome.InvalidLink;
        }

        var result = await users.ResetPasswordAsync(account, code, newPassword).ConfigureAwait(false);
        if (!result.Succeeded)
        {
            return result.Errors.Any(e => e.Code == "InvalidToken") ? PasswordOutcome.InvalidLink : PasswordOutcome.Rejected;
        }

        if (!account.EmailConfirmed)
        {
            // The address is proven only now: an identity linked before may be someone else's (comptes.md, rule 22).
            foreach (var login in await users.GetLoginsAsync(account).ConfigureAwait(false))
            {
                await users.RemoveLoginAsync(account, login.LoginProvider, login.ProviderKey).ConfigureAwait(false);
            }
        }

        account.EmailConfirmed = true;
        account.LockoutEnd = null;
        account.AccessFailedCount = 0;
        await users.UpdateAsync(account).ConfigureAwait(false);
        await signIn.SignInAsync(account, isPersistent: true).ConfigureAwait(false);
        return PasswordOutcome.Done;
    }

    public async Task<PasswordOutcome> ChangeAsync(Guid accountId, string currentPassword, string newPassword)
    {
        var account = await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The signed-in account no longer exists.");
        var result = await users.ChangePasswordAsync(account, currentPassword, newPassword).ConfigureAwait(false);
        if (!result.Succeeded)
        {
            return result.Errors.Any(e => e.Code == "PasswordMismatch") ? PasswordOutcome.WrongPassword : PasswordOutcome.Rejected;
        }

        await signIn.RefreshSignInAsync(account).ConfigureAwait(false);
        return PasswordOutcome.Done;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The password e-mail of account {AccountId} could not be sent.")]
    private partial void LogSendFailed(Exception exception, Guid accountId);
}
