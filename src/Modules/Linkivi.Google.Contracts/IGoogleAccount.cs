namespace Linkivi.Google.Contracts;

/// <summary>
/// The Google account of the current organization (connexions.md, « Compte Google »; ADR 0043): one per company, shared by its members and by
/// the Google applications, which only reads the files chosen one by one.
/// </summary>
public interface IGoogleAccount
{
    /// <summary>
    /// « Continuer avec Google »: Google, then back to Réglages › Applications with « google=connected », « refused », « unticked »,
    /// « blocked », « failed » or « unavailable ». Owner and administrators only.
    /// </summary>
    const string ConnectPath = "/google/connect";

    /// <summary>The account the organization connected; null when none.</summary>
    Task<GoogleAccountView?> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>« Déconnecter »: forgets the account and asks Google to revoke its access; the files chosen are kept. Owner and administrators only.</summary>
    Task DisconnectAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// « Mise à jour automatique » (applications.md, rule 124): a file changed in Google is taken again on its own, for the whole company and
    /// every Google application. On unless turned off.
    /// </summary>
    Task<bool> AutoUpdateAsync(CancellationToken cancellationToken = default);

    /// <summary>Turns « Mise à jour automatique » on or off. Owner and administrators only.</summary>
    Task SetAutoUpdateAsync(bool enabled, CancellationToken cancellationToken = default);
}

/// <summary>
/// The account as Réglages › Applications shows it: its e-mail, when it was connected and by whom, and how many files the company chose.
/// </summary>
public sealed record GoogleAccountView(string Email, DateTimeOffset ConnectedAt, string ConnectedBy, int Files)
{
    /// <summary>Google refused its access (withdrawn or expired): « À reconnecter ».</summary>
    public bool Lost { get; init; }
}
