using Linkivi.Accounts.Contracts;
using Linkivi.Accounts.Data;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Accounts;

internal sealed class AccountDirectory(AccountsDbContext db) : IAccountDirectory
{
    public async Task<IReadOnlyDictionary<Guid, AccountSummary>> FindAsync(IEnumerable<Guid> accountIds, CancellationToken cancellationToken = default)
    {
        var ids = accountIds.Distinct().ToList();
        return await db.Users.Where(a => ids.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => new AccountSummary(a.Id, a.DisplayName, a.Email!, a.Language), cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<AccountSummary?> FindByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        var normalized = email.Trim().ToUpperInvariant();
        return await db.Users.Where(a => a.NormalizedEmail == normalized)
            .Select(a => new AccountSummary(a.Id, a.DisplayName, a.Email!, a.Language))
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyCollection<Guid>> VerifiedAsync(IEnumerable<Guid> accountIds, CancellationToken cancellationToken = default)
    {
        var ids = accountIds.Distinct().ToList();
        return await db.Users.Where(a => ids.Contains(a.Id) && a.EmailConfirmed).Select(a => a.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task DeleteAsync(Guid accountId, CancellationToken cancellationToken = default) =>
        db.Users.Where(a => a.Id == accountId).ExecuteDeleteAsync(cancellationToken);
}
