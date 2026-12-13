using Linkivi.Integrations.Contracts;
using Microsoft.Extensions.Configuration;

namespace Linkivi.Integrations;

/// <summary>
/// The fallback of the server's configuration (rule 16): <c>&lt;Key&gt;:ClientId</c> and <c>&lt;Key&gt;:ClientSecret</c>, with
/// <c>TeamId</c> and <c>KeyId</c> for Apple, win over the console when both are set.
/// </summary>
internal sealed class ServerSettings(IConfiguration configuration)
{
    /// <summary>« Canva » for « canva »: the section of the configuration.</summary>
    public static string Section(string key) => char.ToUpperInvariant(key[0]) + key[1..];

    /// <summary>The environment variables that set it, as the console names them (« Canva__ClientId, Canva__ClientSecret »).</summary>
    public static string Variables(string key) => $"{Section(key)}__ClientId, {Section(key)}__ClientSecret";

    public ProviderCredentials? For(string key)
    {
        var section = configuration.GetSection(Section(key));
        return section["ClientId"] is { Length: > 0 } id && !string.IsNullOrWhiteSpace(id) && section["ClientSecret"] is { Length: > 0 } secret
            && !string.IsNullOrWhiteSpace(secret)
            ? new ProviderCredentials(id.Trim(), secret, Blank(section["TeamId"]), Blank(section["KeyId"]))
            : null;
    }

    /// <summary>The address the provider sends back to: <c>&lt;Key&gt;:RedirectUri</c> when set, otherwise this server's public address.</summary>
    public string Callback(ShippedProvider provider, string origin) =>
        configuration[$"{Section(provider.Key)}:RedirectUri"] is { Length: > 0 } configured
            ? configured
            : (configuration["Platform:PublicUrl"] is { Length: > 0 } publicUrl ? publicUrl : origin).TrimEnd('/') + provider.Callback;

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
