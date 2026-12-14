using Linkivi.Integrations.Contracts;

namespace Linkivi.Canva;

/// <summary>
/// Canva Connect, or the fake Canva of the tests and the demo (« Canva:Source », ADR 0034), with Linkivi's registration at Canva as the
/// console gives it (ADR 0035).
/// </summary>
internal interface ICanvaProvider
{
    /// <summary>Where the browser goes to let Linkivi read the designs, with the PKCE challenge (S256).</summary>
    string AuthorizeAddress(ProviderCredentials credentials, string state, string challenge, string redirect);

    /// <summary>The account behind an authorization code; null when Canva refuses it or does not answer.</summary>
    Task<CanvaGrant?> ExchangeAsync(ProviderCredentials credentials, string code, string verifier, string redirect, CancellationToken cancellationToken);

    /// <summary>Asks Canva to forget an access; a failure is only logged by the caller.</summary>
    Task RevokeAsync(ProviderCredentials credentials, string refreshToken, CancellationToken cancellationToken);
}

/// <summary>
/// What a connection gives: the token to come back with, who the account is, the name Canva shows for it, and whether Canva lets Linkivi
/// read the folders.
/// </summary>
internal sealed record CanvaGrant(string RefreshToken, string UserId, string TeamId, string DisplayName, bool ReadsFolders = true);

/// <summary>
/// The settings of Canva on the server. The client id, secret and return address are not here: they are plugged in the console, or set
/// as a fallback in <c>Canva:ClientId</c>, <c>Canva:ClientSecret</c> and <c>Canva:RedirectUri</c>, which the Integrations module reads (ADR 0035).
/// </summary>
public sealed class CanvaOptions
{
    public const string Section = "Canva";

    /// <summary>« Web » (the default) or « Fake » for the tests, the demo and local work.</summary>
    public string Source { get; set; } = "Web";

    public int TimeoutSeconds { get; set; } = 10;

    /// <summary>How often « Mise à jour automatique » runs, in minutes; 0 stops it (the tests run it themselves).</summary>
    public int FollowMinutes { get; set; } = 1;
}
