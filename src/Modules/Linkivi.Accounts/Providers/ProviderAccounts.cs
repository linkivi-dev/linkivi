using Linkivi.Accounts.Data;
using Linkivi.Integrations.Contracts;
using Linkivi.Organizations.Contracts;
using Linkivi.Ui;
using Microsoft.AspNetCore.Identity;

namespace Linkivi.Accounts.Providers;

/// <summary>What became of a sign-in with a provider (comptes.md, rules 21, 22 and 25).</summary>
public enum ProviderSignInOutcome
{
    SignedIn,

    /// <summary>Unknown address: the person names their company before anything is created (rule 22).</summary>
    NeedsCompany,

    /// <summary>An account has the address, but the provider does not vouch for it (rule 21).</summary>
    Unverified,

    /// <summary>The provider gave no address.</summary>
    NoEmail,

    /// <summary>An invitation waits for the address, but the provider does not vouch for it: the link of the e-mail accepts it.</summary>
    InvitationWaiting,

    /// <summary>The account already has another identity at this provider (rule 23: one per provider).</summary>
    OtherIdentity,

    /// <summary>The Linkivi team signs in only with its password (rule 25).</summary>
    SuperAdmin,

    /// <summary>The linked account still waits for the verification of its address (rule 7).</summary>
    NotVerified,

    Failed,
}

public enum ProviderSpaceOutcome { SignedIn, CheckInbox, EmailTaken, EmailInvalid, Failed }

public sealed record ProviderSignInResult(ProviderSignInOutcome Outcome, string? Language = null);

/// <summary>
/// The accounts behind the identities of the providers (comptes.md, rules 21 to 25): recognize, create a space, accept an invitation. The
/// identities are ASP.NET Identity's external logins (ADR 0035); their display name keeps the address the provider gave, shown in Mon compte.
/// </summary>
public sealed class ProviderAccounts(
    UserManager<Account> users, SignInManager<Account> signIn, AccountService accounts, IOrganizationDirectory organizations, IInvitations invitations)
{
    public async Task<ProviderSignInResult> SignInAsync(ProviderIdentity identity, string? browserLanguage, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(identity);
        if (await users.FindByLoginAsync(identity.Key, identity.Subject).ConfigureAwait(false) is { } linked)
        {
            return linked.IsSuperAdmin ? new(ProviderSignInOutcome.SuperAdmin)
                : !linked.EmailConfirmed ? new(ProviderSignInOutcome.NotVerified)
                : await EnterAsync(linked, browserLanguage).ConfigureAwait(false);
        }

        if (string.IsNullOrWhiteSpace(identity.Email))
        {
            return new(ProviderSignInOutcome.NoEmail);
        }

        var email = AccountService.NormalizeEmail(identity.Email);
        if (await users.FindByEmailAsync(email).ConfigureAwait(false) is { } known)
        {
            return known.IsSuperAdmin ? new(ProviderSignInOutcome.SuperAdmin)
                : !identity.EmailVerified ? new(ProviderSignInOutcome.Unverified)
                : await LinkByAddressAsync(known, identity, browserLanguage).ConfigureAwait(false);
        }

        if (await invitations.PendingForAsync(email, cancellationToken).ConfigureAwait(false) is not null)
        {
            return identity.EmailVerified
                ? await JoinAsync(identity, email, browserLanguage, cancellationToken).ConfigureAwait(false)
                : new(ProviderSignInOutcome.InvitationWaiting);
        }

        return new(ProviderSignInOutcome.NeedsCompany);
    }

    /// <summary>
    /// « Créer mon espace » (rule 22), as at sign-up (rules 4 and 5): the account, its company, the « Défaut » zone, all or nothing. The
    /// address the provider vouches for is verified; another one, or one it does not vouch for, gets a verification e-mail (decision 14).
    /// </summary>
    public async Task<ProviderSpaceOutcome> CreateSpaceAsync(
        ProviderIdentity identity, string organizationName, string displayName, string email, string timeZone, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(identity);
        var address = AccountService.NormalizeEmail(email);
        if (await users.FindByEmailAsync(address).ConfigureAwait(false) is not null)
        {
            return ProviderSpaceOutcome.EmailTaken;
        }

        var verified = identity.EmailVerified && string.Equals(address, identity.Email?.Trim(), StringComparison.OrdinalIgnoreCase);
        var account = NewAccount(address, displayName, verified);
        var created = await users.CreateAsync(account).ConfigureAwait(false);
        if (!created.Succeeded)
        {
            return created.Errors.Any(e => e.Code is "InvalidEmail" or "InvalidUserName") ? ProviderSpaceOutcome.EmailInvalid : ProviderSpaceOutcome.EmailTaken;
        }

        if (!(await users.AddLoginAsync(account, Login(identity)).ConfigureAwait(false)).Succeeded)
        {
            await users.DeleteAsync(account).ConfigureAwait(false);
            return ProviderSpaceOutcome.Failed;
        }

        try
        {
            await organizations.CreateWithOwnerAsync(
                new NewOrganization(organizationName.Trim(), timeZone, account.Id, account.Language), cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await users.DeleteAsync(account).ConfigureAwait(false);
            throw;
        }

        if (!verified)
        {
            await accounts.SendVerificationAsync(account, cancellationToken).ConfigureAwait(false);
            return ProviderSpaceOutcome.CheckInbox;
        }

        await signIn.SignInAsync(account, isPersistent: true).ConfigureAwait(false);
        return ProviderSpaceOutcome.SignedIn;
    }

    /// <summary>
    /// The provider vouches for the address of an account (rule 21): its identity is linked, the account is verified. An account never
    /// verified was perhaps created by someone else with this address: its password and other identities are removed first.
    /// </summary>
    private async Task<ProviderSignInResult> LinkByAddressAsync(Account known, ProviderIdentity identity, string? browserLanguage)
    {
        var logins = await users.GetLoginsAsync(known).ConfigureAwait(false);
        if (known.EmailConfirmed && logins.Any(l => l.LoginProvider == identity.Key))
        {
            return new(ProviderSignInOutcome.OtherIdentity);
        }

        if (!known.EmailConfirmed)
        {
            await ForgetUnprovenWaysAsync(users, known).ConfigureAwait(false);
            known.EmailConfirmed = true;
            await users.UpdateAsync(known).ConfigureAwait(false);
        }

        return (await users.AddLoginAsync(known, Login(identity)).ConfigureAwait(false)).Succeeded
            ? await EnterAsync(known, browserLanguage).ConfigureAwait(false)
            : new(ProviderSignInOutcome.Failed);
    }

    /// <summary>
    /// Before an account is verified, whoever created it may not be the owner of the address: once the address is proven by another way,
    /// its password and its identities are removed, and its sessions end.
    /// </summary>
    internal static async Task ForgetUnprovenWaysAsync(UserManager<Account> users, Account account)
    {
        if (await users.HasPasswordAsync(account).ConfigureAwait(false))
        {
            await users.RemovePasswordAsync(account).ConfigureAwait(false);
        }

        foreach (var login in await users.GetLoginsAsync(account).ConfigureAwait(false))
        {
            await users.RemoveLoginAsync(account, login.LoginProvider, login.ProviderKey).ConfigureAwait(false);
        }

        await users.UpdateSecurityStampAsync(account).ConfigureAwait(false);
    }

    /// <summary>An invitation waits for the address the provider vouches for: it is accepted, no space is created (rule 22).</summary>
    private async Task<ProviderSignInResult> JoinAsync(ProviderIdentity identity, string email, string? browserLanguage, CancellationToken cancellationToken)
    {
        var account = NewAccount(email, identity.Name ?? email, verified: true);
        account.HasSignedIn = false;
        if (!(await users.CreateAsync(account).ConfigureAwait(false)).Succeeded)
        {
            return new(ProviderSignInOutcome.Failed);
        }

        if (!(await users.AddLoginAsync(account, Login(identity)).ConfigureAwait(false)).Succeeded
            || await invitations.AcceptPendingAsync(email, account.Id, cancellationToken).ConfigureAwait(false) != InvitationAcceptance.Accepted)
        {
            await users.DeleteAsync(account).ConfigureAwait(false);
            return new(ProviderSignInOutcome.Failed);
        }

        return await EnterAsync(account, browserLanguage).ConfigureAwait(false);
    }

    private async Task<ProviderSignInResult> EnterAsync(Account account, string? browserLanguage)
    {
        await accounts.AdoptFirstLanguageAsync(account, browserLanguage).ConfigureAwait(false);
        await signIn.SignInAsync(account, isPersistent: true).ConfigureAwait(false);
        return new(ProviderSignInOutcome.SignedIn, account.Language);
    }

    private static Account NewAccount(string email, string displayName, bool verified) => new()
    {
        Id = Guid.CreateVersion7(),
        UserName = email,
        Email = email,
        EmailConfirmed = verified,
        DisplayName = Shorten(string.IsNullOrWhiteSpace(displayName) ? email : displayName.Trim()),
        Language = Cultures.IsSupported(Cultures.Current) ? Cultures.Current : Cultures.Default,
        HasSignedIn = true,
    };

    private static string Shorten(string name) => name.Length > Account.DisplayNameMaxLength ? name[..Account.DisplayNameMaxLength] : name;

    internal static UserLoginInfo Login(ProviderIdentity identity) => new(identity.Key, identity.Subject, identity.Email);
}
