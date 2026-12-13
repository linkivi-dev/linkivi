using System.Text.Json;
using Linkivi.Integrations.SignIn;
using Microsoft.Extensions.Logging;

namespace Linkivi.Integrations.Added;

/// <summary>What the discovery address of an OpenID Connect provider gives (administration.md, rule 17).</summary>
internal sealed record Discovered(string Authorize, string Token, string? UserInfo, string Issuer, bool Pkce);

/// <summary>Reads the discovery address of an added OpenID Connect provider; the fake one invents the addresses, without network.</summary>
internal interface IProviderDiscovery
{
    Task<Discovered?> ReadAsync(Uri address, CancellationToken cancellationToken = default);
}

/// <summary>
/// The real discovery: « /.well-known/openid-configuration », through the client that refuses private addresses. Every address it gives
/// must itself be a safe HTTPS address.
/// </summary>
internal sealed partial class WebProviderDiscovery(IHttpClientFactory clients, ILogger<WebProviderDiscovery> logger) : IProviderDiscovery
{
    public async Task<Discovered?> ReadAsync(Uri address, CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await clients.CreateClient(WebIdentityExchange.Guarded).GetAsync(address, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || SafeAddress.Check(IdToken.Text(root, "authorization_endpoint")) is not { } authorize
                || SafeAddress.Check(IdToken.Text(root, "token_endpoint")) is not { } token
                || IdToken.Text(root, "issuer") is not { Length: > 0 } issuer)
            {
                return null;
            }

            var pkce = root.TryGetProperty("code_challenge_methods_supported", out var methods) && methods.ValueKind == JsonValueKind.Array
                && methods.EnumerateArray().Any(m => m.ValueKind == JsonValueKind.String && m.GetString() == "S256");
            return new Discovered(authorize.AbsoluteUri, token.AbsoluteUri, SafeAddress.Check(IdToken.Text(root, "userinfo_endpoint"))?.AbsoluteUri, issuer, pkce);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            LogFailed(logger, address.Host, e);
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The discovery address of {Host} could not be read.")]
    private static partial void LogFailed(ILogger logger, string host, Exception exception);
}

/// <summary>The tests and the demo: the addresses follow from the discovery address, nothing is asked.</summary>
internal sealed class FakeProviderDiscovery : IProviderDiscovery
{
    public Task<Discovered?> ReadAsync(Uri address, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(address);
        var origin = address.GetLeftPart(UriPartial.Authority);
        return Task.FromResult<Discovered?>(new Discovered(origin + "/authorize", origin + "/token", origin + "/userinfo", origin, Pkce: true));
    }
}
