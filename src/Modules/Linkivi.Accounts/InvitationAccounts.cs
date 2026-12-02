using Linkivi.Accounts.Contracts;
using Linkivi.Accounts.Data;
using Linkivi.Organizations.Contracts;
using Linkivi.Ui;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;

namespace Linkivi.Accounts;

public enum JoinOutcome { Joined, InvitationInvalid, OtherOrganization, WrongAccount, Invalid, LockedOut, EmailTaken, PasswordRejected }

/// <summary>
/// Joining an organization from an invitation link (spec organisations.md, rule 7). The link was
/// sent to the address, so it also proves the address: no verification e-mail follows.
/// </summary>
public sealed class InvitationAccounts(
    UserManager<Account> users,
    SignInManager<Account> signIn,
    AccountService accounts,
    IInvitations invitations,
    ISignedInPerson person,
    IHttpContextAccessor http)
{
    /// <summary>A person without an account creates one with the invited address.</summary>
    public async Task<JoinOutcome> CreateAndJoinAsync(InvitationDetails invitation, string code, string displayName, string password, string language)
    {
        ArgumentNullException.ThrowIfNull(invitation);
        var account = new Account
        {
            Id = Guid.CreateVersion7(),
            UserName = invitation.Email,
            Email = invitation.Email,
            EmailConfirmed = true,
            DisplayName = displayName.Trim(),
            Language = Cultures.IsSupported(language) ? language : Cultures.Default,
            HasSignedIn = true,
        };
        var created = await users.CreateAsync(account, password).ConfigureAwait(false);
        if (!created.Succeeded)
        {
            return created.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName") ? JoinOutcome.EmailTaken : JoinOutcome.PasswordRejected;
        }

        if (await invitations.AcceptAsync(invitation.Id, code, account.Id).ConfigureAwait(false) != InvitationAcceptance.Accepted)
        {
            await users.DeleteAsync(account).ConfigureAwait(false);
            return JoinOutcome.InvitationInvalid;
        }

        await signIn.SignInAsync(account, isPersistent: true).ConfigureAwait(false);
        Enter(account.Language);
        return JoinOutcome.Joined;
    }

    /// <summary>A person who already has an account signs in with it, with the usual lockout.</summary>
    public async Task<JoinOutcome> SignInAndJoinAsync(InvitationDetails invitation, string code, string password)
    {
        ArgumentNullException.ThrowIfNull(invitation);
        var result = await accounts.SignInAsync(invitation.Email, password, Cultures.FromCookie(http.HttpContext!)).ConfigureAwait(false);
        if (result.Outcome == SignInOutcome.NotVerified && await users.FindByEmailAsync(invitation.Email).ConfigureAwait(false) is { } unverified)
        {
            unverified.EmailConfirmed = true;
            await users.UpdateAsync(unverified).ConfigureAwait(false);
            await users.UpdateSecurityStampAsync(unverified).ConfigureAwait(false);
            await signIn.SignInAsync(unverified, isPersistent: true).ConfigureAwait(false);
            result = new SignInResult(SignInOutcome.Success, unverified.Language);
        }

        return result.Outcome switch
        {
            SignInOutcome.Success => await AcceptAsync(invitation, code, (await users.FindByEmailAsync(invitation.Email).ConfigureAwait(false))!.Id, result.Language).ConfigureAwait(false),
            SignInOutcome.LockedOut => JoinOutcome.LockedOut,
            _ => JoinOutcome.Invalid,
        };
    }

    /// <summary>A person already signed in with the invited address.</summary>
    public Task<JoinOutcome> JoinAsync(InvitationDetails invitation, string code)
    {
        ArgumentNullException.ThrowIfNull(invitation);
        return person.Account is { } account && string.Equals(account.Email, invitation.Email, StringComparison.OrdinalIgnoreCase)
            ? AcceptAsync(invitation, code, account.Id, account.Language)
            : Task.FromResult(JoinOutcome.WrongAccount);
    }

    private async Task<JoinOutcome> AcceptAsync(InvitationDetails invitation, string code, Guid accountId, string? language)
    {
        switch (await invitations.AcceptAsync(invitation.Id, code, accountId).ConfigureAwait(false))
        {
            case InvitationAcceptance.OtherOrganization:
                return JoinOutcome.OtherOrganization;
            case InvitationAcceptance.Invalid:
                return JoinOutcome.InvitationInvalid;
        }

        Enter(language);
        return JoinOutcome.Joined;
    }

    /// <summary>The person lands in the organization they just joined, in their own language.</summary>
    private void Enter(string? language)
    {
        if (Cultures.IsSupported(language))
        {
            Cultures.WriteCookie(http.HttpContext!, language!);
        }
    }
}
