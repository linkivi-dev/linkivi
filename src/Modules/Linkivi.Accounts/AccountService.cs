using Linkivi.Accounts.Data;
using Linkivi.Accounts.Emails;
using Linkivi.Organizations.Contracts;
using Linkivi.Ui;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace Linkivi.Accounts;

public sealed record SignUpRequest(
    string OrganizationName, string DisplayName, string Email, string Password, string Language, string TimeZone);

public enum SignUpOutcome { Created, EmailTaken, PasswordRejected }

public enum SignInOutcome { Success, Invalid, NotVerified, LockedOut }

public sealed record SignInResult(SignInOutcome Outcome, string? Language = null, TimeSpan? RetryAfter = null);

/// <summary>Sign-up, e-mail verification and sign-in (spec comptes.md, rules 4 to 12).</summary>
public sealed partial class AccountService(
    UserManager<Account> users,
    SignInManager<Account> signIn,
    IOrganizationDirectory organizations,
    AccountEmails emails,
    AccountLinks links,
    TimeProvider clock,
    ILogger<AccountService> logger)
{
    public async Task<SignUpOutcome> SignUpAsync(SignUpRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var email = NormalizeEmail(request.Email);
        if (await users.FindByEmailAsync(email).ConfigureAwait(false) is not null)
        {
            return SignUpOutcome.EmailTaken;
        }

        var account = new Account
        {
            Id = Guid.CreateVersion7(),
            UserName = email,
            Email = email,
            DisplayName = request.DisplayName.Trim(),
            Language = Cultures.IsSupported(request.Language) ? request.Language : Cultures.Default,
        };
        var created = await users.CreateAsync(account, request.Password).ConfigureAwait(false);
        if (!created.Succeeded)
        {
            return created.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName")
                ? SignUpOutcome.EmailTaken
                : SignUpOutcome.PasswordRejected;
        }

        try
        {
            await organizations.CreateWithOwnerAsync(
                new NewOrganization(request.OrganizationName, request.TimeZone, account.Id, account.Language), cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await users.DeleteAsync(account).ConfigureAwait(false);
            throw;
        }

        await SendVerificationAsync(account, cancellationToken).ConfigureAwait(false);
        return SignUpOutcome.Created;
    }

    /// <summary>Sends a new verification link when the address has an unverified account; silent otherwise.</summary>
    public async Task ResendVerificationAsync(string email, CancellationToken cancellationToken = default)
    {
        var account = await users.FindByEmailAsync(NormalizeEmail(email)).ConfigureAwait(false);
        if (account is { EmailConfirmed: false })
        {
            await SendVerificationAsync(account, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Confirms the address and opens a session. False when the link is expired or wrong.</summary>
    public async Task<bool> ConfirmEmailAndSignInAsync(Guid accountId, string code)
    {
        var account = await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false);
        if (account is null || !(await users.ConfirmEmailAsync(account, code).ConfigureAwait(false)).Succeeded)
        {
            return false;
        }

        await signIn.SignInAsync(account, isPersistent: true).ConfigureAwait(false);
        return true;
    }

    public async Task<SignInResult> SignInAsync(string email, string password)
    {
        var account = await users.FindByEmailAsync(NormalizeEmail(email)).ConfigureAwait(false);
        if (account is null)
        {
            return new(SignInOutcome.Invalid);
        }

        var result = await signIn.PasswordSignInAsync(account, password, isPersistent: true, lockoutOnFailure: true).ConfigureAwait(false);
        if (result.Succeeded)
        {
            return new(SignInOutcome.Success, account.Language);
        }

        if (result.IsLockedOut)
        {
            var end = await users.GetLockoutEndDateAsync(account).ConfigureAwait(false) ?? clock.GetUtcNow();
            return new(SignInOutcome.LockedOut, RetryAfter: end - clock.GetUtcNow());
        }

        if (result.IsNotAllowed && await users.CheckPasswordAsync(account, password).ConfigureAwait(false))
        {
            return new(SignInOutcome.NotVerified);
        }

        return new(SignInOutcome.Invalid);
    }

    public Task SignOutAsync() => signIn.SignOutAsync();

    internal static string NormalizeEmail(string email) => email.Trim();

    private async Task SendVerificationAsync(Account account, CancellationToken cancellationToken)
    {
        var code = await users.GenerateEmailConfirmationTokenAsync(account).ConfigureAwait(false);
        try
        {
            await emails.SendVerificationAsync(account, links.VerifyEmail(account.Id, code), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogSendFailed(exception, account.Id);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The verification e-mail of account {AccountId} could not be sent.")]
    private partial void LogSendFailed(Exception exception, Guid accountId);
}
