namespace Linkivi.Accounts.Contracts;

/// <summary>What other modules may read about accounts.</summary>
public interface IAccountDirectory
{
    /// <summary>Each known account among the ids; unknown ids are left out.</summary>
    Task<IReadOnlyDictionary<Guid, AccountSummary>> FindAsync(IEnumerable<Guid> accountIds, CancellationToken cancellationToken = default);

    /// <summary>The account with this address, whatever its case and surrounding spaces.</summary>
    Task<AccountSummary?> FindByEmailAsync(string email, CancellationToken cancellationToken = default);

    /// <summary>The accounts among the ids whose address is verified (comptes.md, rule 7).</summary>
    Task<IReadOnlyCollection<Guid>> VerifiedAsync(IEnumerable<Guid> accountIds, CancellationToken cancellationToken = default);

    /// <summary>Deletes a member's account once removed from its organization (organisations.md, rule 18). Unknown ids are ignored.</summary>
    Task DeleteAsync(Guid accountId, CancellationToken cancellationToken = default);
}
