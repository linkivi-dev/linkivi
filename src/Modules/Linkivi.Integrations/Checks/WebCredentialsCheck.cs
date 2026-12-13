using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using Linkivi.Integrations.Contracts;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;

namespace Linkivi.Integrations.Checks;

/// <summary>
/// The real providers: a made-up code sent to the token address with the credentials, and the answer read by <see cref="TokenAnswer"/>.
/// Never tried with real credentials yet (verifications-reelles.md).
/// </summary>
internal sealed partial class WebCredentialsCheck(TimeProvider clock, ILogger<WebCredentialsCheck> logger) : ICredentialsCheck, IDisposable
{
    private readonly HttpClient client = CreateClient();

    public async Task<CheckResult> CheckAsync(ShippedProvider provider, ProviderCredentials credentials, string callback, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(credentials);
        var secret = provider.IsApple ? AppleSecret.Create(credentials, clock.GetUtcNow()) : credentials.ClientSecret;
        if (secret is null)
        {
            return new CheckResult(CheckOutcome.Refused, "invalid_key");
        }

        var fields = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = "linkivi-test-" + Base64UrlTextEncoder.Encode(RandomNumberGenerator.GetBytes(12)),
            ["redirect_uri"] = callback,
        };
        using var request = Build(provider, credentials.ClientId, secret, fields);
        try
        {
            using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return TokenAnswer.Read(response.StatusCode, body);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            LogUnreachable(logger, provider.Key, e);
            return new CheckResult(CheckOutcome.Unreachable, e.Message);
        }
    }

    public void Dispose() => client.Dispose();

    private static HttpRequestMessage Build(ShippedProvider provider, string clientId, string secret, Dictionary<string, string> fields)
    {
        if (provider.Auth == TokenAuth.Query)
        {
            fields["client_id"] = clientId;
            fields["client_secret"] = secret;
            return new HttpRequestMessage(HttpMethod.Get, QueryHelpers.AddQueryString(provider.TokenAddress, fields!));
        }

        if (provider.Auth == TokenAuth.Form)
        {
            fields["client_id"] = clientId;
            fields["client_secret"] = secret;
        }

        var request = new HttpRequestMessage(HttpMethod.Post, provider.TokenAddress) { Content = new FormUrlEncodedContent(fields) };
        if (provider.Auth == TokenAuth.Basic)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{clientId}:{secret}")));
        }

        return request;
    }

    private static HttpClient CreateClient()
    {
        var created = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
        {
            Timeout = TimeSpan.FromSeconds(10),
        };
        created.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        created.DefaultRequestHeaders.UserAgent.ParseAdd("Linkivi");
        return created;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The token address of {Key} did not answer the credentials test.")]
    private static partial void LogUnreachable(ILogger logger, string key, Exception exception);
}
