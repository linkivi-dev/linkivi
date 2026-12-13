namespace Linkivi.Accounts.Contracts;

/// <summary>
/// The identities linked to a sign-in provider (comptes.md, rule 23), for « Supprimer le fournisseur » in the console (administration.md,
/// rule 17): how many there are, and erasing them all. The accounts stay.
/// </summary>
public interface IProviderIdentities
{
    Task<int> CountAsync(string providerKey, CancellationToken cancellationToken = default);

    /// <summary>Erases every identity of this provider; returns how many were erased.</summary>
    Task<int> ForgetAsync(string providerKey, CancellationToken cancellationToken = default);
}
