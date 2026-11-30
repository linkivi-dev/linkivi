namespace Linkivi.Accounts.Contracts;

/// <summary>What other modules may read about accounts.</summary>
public interface IAccountDirectory
{
    /// <summary>The display name of each known account; unknown ids are left out.</summary>
    Task<IReadOnlyDictionary<Guid, string>> DisplayNamesAsync(IEnumerable<Guid> accountIds, CancellationToken cancellationToken = default);
}
