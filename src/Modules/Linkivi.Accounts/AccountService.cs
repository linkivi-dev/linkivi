using Linkivi.Accounts.Data;
using Linkivi.Accounts.Emails;
using Linkivi.Organizations.Contracts;
using Linkivi.Ui;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Accounts;

public sealed record SignUpRequest(
    string OrganizationName, string DisplayName, string Email, string Password, string Language, string TimeZone);

public enum SignUpOutcome { Created, EmailTaken, EmailInvalid, PasswordRejected }

public enum SignInOutcome { Success, Invalid, NotVerified, LockedOut }

public sealed record SignInResult(SignInOutcome Outcome, string? Language = null, TimeSpan? RetryAfter = null);

/// <summary>Sign-up, e-mail verification and sign-in (spec comptes.md, rules 4 to 12 and 16).</summary>
public sealed class AccountService(
    UserManager<Account> users,
    SignInManager<Account> signIn,
    IOrganizationDirectory organizations,
    AccountEmails emails,
    AccountLinks links,
    SignInGuard guard,
    TimeProvider clock)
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
            HasSignedIn = true,
        };
        IdentityResult created;
        try
        {
            created = await users.CreateAsync(account, request.Password).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            return SignUpOutcome.EmailTaken;
        }

        if (!created.Succeeded)
        {
            return created.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName") ? SignUpOutcome.EmailTaken
                : created.Errors.Any(e => e.Code is "InvalidEmail" or "InvalidUserName") ? SignUpOutcome.EmailInvalid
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

    /// <summary>
    /// Confirms the address and opens a session. The link then stops working: false when it is
    /// expired, wrong, already used, or the account is locked.
    /// </summary>
    public async Task<bool> ConfirmEmailAndSignInAsync(Guid accountId, string code)
    {
        var account = await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false);
        if (account is null || account.EmailConfirmed || await users.IsLockedOutAsync(account).ConfigureAwait(false)
            || !(await users.ConfirmEmailAsync(account, code).ConfigureAwait(false)).Succeeded)
        {
            return false;
        }

        await users.UpdateSecurityStampAsync(account).ConfigureAwait(false);
        await signIn.SignInAsync(account, isPersistent: true).ConfigureAwait(false);
        return true;
    }

    /// <summary>Signs in; <paramref name="browserLanguage"/> is the language chosen in the browser before, if any.</summary>
    public async Task<SignInResult> SignInAsync(string email, string password, string? browserLanguage = null)
    {
        var normalized = NormalizeEmail(email);
        var account = await users.FindByEmailAsync(normalized).ConfigureAwait(false);
        if (account is null)
        {
            users.PasswordHasher.HashPassword(new Account { DisplayName = "", Language = "" }, password);
            var locked = guard.LockedFor(normalized.ToUpperInvariant()) ?? guard.Fail(normalized.ToUpperInvariant());
            return locked is { } retry ? new(SignInOutcome.LockedOut, RetryAfter: retry) : new(SignInOutcome.Invalid);
        }

        if (await users.IsLockedOutAsync(account).ConfigureAwait(false))
        {
            return await LockedOutAsync(account).ConfigureAwait(false);
        }

        if (!account.EmailConfirmed)
        {
            return await UnverifiedAsync(account, password).ConfigureAwait(false);
        }

        var result = await signIn.PasswordSignInAsync(account, password, isPersistent: true, lockoutOnFailure: true).ConfigureAwait(false);
        if (result.Succeeded)
        {
            await AdoptFirstLanguageAsync(account, browserLanguage).ConfigureAwait(false);
            return new(SignInOutcome.Success, account.Language);
        }

        return result.IsLockedOut ? await LockedOutAsync(account).ConfigureAwait(false) : new(SignInOutcome.Invalid);
    }

    public Task SignOutAsync() => signIn.SignOutAsync();

    internal static string NormalizeEmail(string email) => email.Trim();

    /// <summary>An unverified account only says so to someone who knows its password, and failures count.</summary>
    private async Task<SignInResult> UnverifiedAsync(Account account, string password)
    {
        if (await users.CheckPasswordAsync(account, password).ConfigureAwait(false))
        {
            await users.ResetAccessFailedCountAsync(account).ConfigureAwait(false);
            return new(SignInOutcome.NotVerified);
        }

        await users.AccessFailedAsync(account).ConfigureAwait(false);
        return await users.IsLockedOutAsync(account).ConfigureAwait(false)
            ? await LockedOutAsync(account).ConfigureAwait(false)
            : new(SignInOutcome.Invalid);
    }

    private async Task<SignInResult> LockedOutAsync(Account account)
    {
        var end = await users.GetLockoutEndDateAsync(account).ConfigureAwait(false) ?? clock.GetUtcNow();
        return new(SignInOutcome.LockedOut, RetryAfter: end - clock.GetUtcNow());
    }

    /// <summary>Rule 16: at the first sign-in, the language already chosen in the browser becomes the account's.</summary>
    internal async Task AdoptFirstLanguageAsync(Account account, string? browserLanguage)
    {
        if (account.HasSignedIn)
        {
            return;
        }

        account.HasSignedIn = true;
        if (Cultures.IsSupported(browserLanguage))
        {
            account.Language = browserLanguage!;
        }

        await users.UpdateAsync(account).ConfigureAwait(false);
    }

    internal async Task SendVerificationAsync(Account account, CancellationToken cancellationToken)
    {
        var code = await users.GenerateEmailConfirmationTokenAsync(account).ConfigureAwait(false);
        await emails.SendVerificationAsync(account, links.VerifyEmail(account.Id, code), cancellationToken).ConfigureAwait(false);
    }
}
