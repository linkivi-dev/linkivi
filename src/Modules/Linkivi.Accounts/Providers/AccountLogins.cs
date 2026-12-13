using Linkivi.Accounts.Data;
using Linkivi.Integrations.Contracts;
using Microsoft.AspNetCore.Identity;

namespace Linkivi.Accounts.Providers;

/// <summary>
/// A line of Mon compte › Connexion (comptes.md, rule 23): a provider, the address of the identity linked to it if any, whether its button
/// is shown (<paramref name="IsOn"/>), and whether « Retirer » is allowed.
/// </summary>
public sealed record LoginLine(string Key, string Name, bool IsOn, string? LinkedEmail, bool Linked, bool CanRemove);

/// <summary>The ways a person signs in: the password, and an identity per provider.</summary>
public sealed record SignInMethods(bool HasPassword, IReadOnlyList<LoginLine> Providers)
{
    /// <summary>The ways that work today: the password, and the identities whose provider is on.</summary>
    public int Ways => (HasPassword ? 1 : 0) + Providers.Count(p => p.Linked && p.IsOn);
}

public enum LinkOutcome { Linked, TakenByAnother, Failed }

public enum RemoveOutcome { Removed, LastWay, NotLinked }

/// <summary>
/// Mon compte › Connexion (comptes.md, rules 23 and 24): link an identity, remove one, never the last way to sign in. An identity of a
/// provider switched off stays linked but does not count as a way to sign in.
/// </summary>
public sealed class AccountLogins(UserManager<Account> users, SignInManager<Account> signIn, ISignInProviders providers)
{
    public async Task<SignInMethods> ListAsync(Guid accountId, CancellationToken cancellationToken = default)
    {
        var account = await FindAsync(accountId).ConfigureAwait(false);
        var hasPassword = await users.HasPasswordAsync(account).ConfigureAwait(false);
        if (account.IsSuperAdmin)
        {
            return new SignInMethods(hasPassword, []);
        }

        var logins = await users.GetLoginsAsync(account).ConfigureAwait(false);
        var all = await providers.ListAsync(cancellationToken).ConfigureAwait(false);
        var lines = all.Where(p => p.IsOn || logins.Any(l => l.LoginProvider == p.Key)).Select(p =>
        {
            var login = logins.FirstOrDefault(l => l.LoginProvider == p.Key);
            return new LoginLine(p.Key, p.Name, p.IsOn, login?.ProviderDisplayName, login is not null, CanRemove: false);
        }).OrderByDescending(l => l.Linked).ToList();
        var methods = new SignInMethods(hasPassword, lines);
        return methods with
        {
            Providers = [.. lines.Select(l => l with { CanRemove = l.Linked && (!l.IsOn || methods.Ways > 1) })],
        };
    }

    /// <summary>Links the identity to the signed-in account (« Lier »); the session goes on.</summary>
    public async Task<LinkOutcome> LinkAsync(Guid accountId, ProviderIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        var account = await FindAsync(accountId).ConfigureAwait(false);
        if (await users.FindByLoginAsync(identity.Key, identity.Subject).ConfigureAwait(false) is { } owner)
        {
            return owner.Id == accountId ? LinkOutcome.Linked : LinkOutcome.TakenByAnother;
        }

        if (account.IsSuperAdmin || (await users.GetLoginsAsync(account).ConfigureAwait(false)).Any(l => l.LoginProvider == identity.Key)
            || !(await users.AddLoginAsync(account, ProviderAccounts.Login(identity)).ConfigureAwait(false)).Succeeded)
        {
            return LinkOutcome.Failed;
        }

        await signIn.RefreshSignInAsync(account).ConfigureAwait(false);
        return LinkOutcome.Linked;
    }

    /// <summary>« Retirer »: refused when it is the last way to sign in (rule 23).</summary>
    public async Task<RemoveOutcome> RemoveAsync(Guid accountId, string key, CancellationToken cancellationToken = default)
    {
        var line = (await ListAsync(accountId, cancellationToken).ConfigureAwait(false)).Providers.FirstOrDefault(p => p.Key == key && p.Linked);
        if (line is null)
        {
            return RemoveOutcome.NotLinked;
        }

        if (!line.CanRemove)
        {
            return RemoveOutcome.LastWay;
        }

        var account = await FindAsync(accountId).ConfigureAwait(false);
        var login = (await users.GetLoginsAsync(account).ConfigureAwait(false)).First(l => l.LoginProvider == key);
        await users.RemoveLoginAsync(account, login.LoginProvider, login.ProviderKey).ConfigureAwait(false);
        await signIn.RefreshSignInAsync(account).ConfigureAwait(false);
        return RemoveOutcome.Removed;
    }

    private async Task<Account> FindAsync(Guid accountId) =>
        await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false) ?? throw new InvalidOperationException("The signed-in account no longer exists.");
}
