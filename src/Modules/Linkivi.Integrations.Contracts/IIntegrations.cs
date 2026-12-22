namespace Linkivi.Integrations.Contracts;

/// <summary>
/// The services plugged in the platform's console (administration.md, rules 10 to 16; ADR 0035): Linkivi's own registration at each
/// provider, common to every company. Other modules read it here, never in the configuration.
/// </summary>
public interface IIntegrations
{
    /// <summary>The key of Canva, which unlocks the Canva application (applications.md, rule 98).</summary>
    const string Canva = "canva";

    /// <summary>The key of Google, which signs in and unlocks the Google applications.</summary>
    const string Google = "google";

    /// <summary>
    /// The credentials in effect: those of the server's configuration (<c>&lt;Key&gt;:ClientId</c>, <c>&lt;Key&gt;:ClientSecret</c>) when both
    /// are set, otherwise those of the console; null when the provider is not plugged.
    /// </summary>
    Task<ProviderCredentials?> GetAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>True when the provider is plugged, offers this use and its switch is on (rule 13).</summary>
    Task<bool> IsOnAsync(string key, ProviderUse use, CancellationToken cancellationToken = default);

    /// <summary>
    /// The return address declared at the provider, the one the console shows (rule 11): <c>&lt;Key&gt;:RedirectUri</c> when set, otherwise
    /// <c>Platform:PublicUrl</c>, otherwise <paramref name="origin"/>, followed by the provider's return path; the
    /// applications of a provider that also signs in have a return address of their own, never replaced by <c>RedirectUri</c>.
    /// </summary>
    string Callback(string key, string origin, ProviderUse use = ProviderUse.SignIn);
}

/// <summary>What a provider serves for (rule 13): « Connexion avec … » on the sign-in page, its applications in the Store.</summary>
public enum ProviderUse
{
    SignIn,
    Apps,
}

/// <summary>
/// Linkivi's registration at a provider. For Apple, <see cref="ClientId"/> is the service id, <see cref="ClientSecret"/> the private key
/// (.p8), with the team and key ids.
/// </summary>
public sealed record ProviderCredentials(string ClientId, string ClientSecret, string? TeamId = null, string? KeyId = null)
{
    /// <summary>Never the secret, whatever logs or shows the record.</summary>
    public override string ToString() => $"{nameof(ProviderCredentials)} {{ ClientId = {ClientId} }}";
}
