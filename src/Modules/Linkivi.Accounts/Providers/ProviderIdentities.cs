using Linkivi.Accounts.Contracts;
using Linkivi.Accounts.Data;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Accounts.Providers;

/// <summary>The identities of a provider in ASP.NET Identity's external logins (ADR 0035).</summary>
internal sealed class ProviderIdentities(AccountsDbContext db) : IProviderIdentities
{
    public Task<int> CountAsync(string providerKey, CancellationToken cancellationToken = default) =>
        db.UserLogins.CountAsync(l => l.LoginProvider == providerKey, cancellationToken);

    public Task<int> ForgetAsync(string providerKey, CancellationToken cancellationToken = default) =>
        db.UserLogins.Where(l => l.LoginProvider == providerKey).ExecuteDeleteAsync(cancellationToken);
}
