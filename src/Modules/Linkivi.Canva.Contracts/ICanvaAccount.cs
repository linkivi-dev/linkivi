namespace Linkivi.Canva.Contracts;

/// <summary>
/// The Canva account of the current organization (connexions.md, « Compte Canva » ; ADR 0034): one per company, shared by its members,
/// read only by Linkivi.
/// </summary>
public interface ICanvaAccount
{
    /// <summary>
    /// « Se connecter à Canva »: Canva, then back to Réglages › Applications with « canva=connected », « refused », « failed » or
    /// « unavailable ». Owner and administrators only.
    /// </summary>
    const string ConnectPath = "/canva/connect";

    /// <summary>The account the organization connected; null when none.</summary>
    Task<CanvaAccountView?> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>« Déconnecter » (rule 3): forgets the account and asks Canva to revoke its access; nothing else is erased. Owner and administrators only.</summary>
    Task DisconnectAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// « Mise à jour automatique » (applications.md, rule 101): a design changed in Canva is exported again on its own, for the whole company.
    /// On unless turned off.
    /// </summary>
    Task<bool> AutoUpdateAsync(CancellationToken cancellationToken = default);

    /// <summary>Turns « Mise à jour automatique » on or off; on again at each installation of Canva. Owner and administrators only.</summary>
    Task SetAutoUpdateAsync(bool enabled, CancellationToken cancellationToken = default);
}

/// <summary>The account as Réglages › Applications shows it: the name Canva gives, and when it was connected.</summary>
public sealed record CanvaAccountView(string DisplayName, DateTimeOffset ConnectedAt)
{
    /// <summary>Canva refused its access (withdrawn or expired): « À reconnecter » (applications.md, rule 88; ADR 0036).</summary>
    public bool Lost { get; init; }
}
