using Linkivi.Accounts.Contracts;
using Linkivi.Accounts.Data;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Accounts;

internal sealed class AccountDirectory(AccountsDbContext db) : IAccountDirectory
{
    public async Task<IReadOnlyDictionary<Guid, string>> DisplayNamesAsync(IEnumerable<Guid> accountIds, CancellationToken cancellationToken = default)
    {
        var ids = accountIds.Distinct().ToList();
        return await db.Users.Where(a => ids.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => a.DisplayName, cancellationToken)
            .ConfigureAwait(false);
    }
}
