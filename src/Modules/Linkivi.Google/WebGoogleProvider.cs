using System.Text;
using System.Text.Json;
using Linkivi.Integrations.Contracts;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Linkivi.Google;

/// <summary>
/// Google's OAuth on the web (ADR 0043): authorization with PKCE for the files chosen only (« drive.file »), the code exchanged for tokens,
/// the account read in the id token, which comes straight from Google. Never tried with a real account yet (verifications-reelles.md).
/// </summary>
internal sealed partial class WebGoogleProvider : IGoogleProvider, IDisposable
{
    public const string FilesScope = "https://www.googleapis.com/auth/drive.file";

    private const string Authorize = "https://accounts.google.com/o/oauth2/v2/auth";

    private const string Token = "https://oauth2.googleapis.com/token";

    private const string Revoke = "https://oauth2.googleapis.com/revoke";

    private readonly HttpClient client;
    private readonly ILogger<WebGoogleProvider> logger;

    public WebGoogleProvider(IOptions<GoogleOptions> options, ILogger<WebGoogleProvider> logger)
    {
        this.logger = logger;
        client = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
        {
            Timeout = TimeSpan.FromSeconds(Math.Max(1, options.Value.TimeoutSeconds)),
        };
    }

    /// <summary>« prompt=consent » with « access_type=offline »: Google gives a refresh token each time, not only the first.</summary>
    public string AuthorizeAddress(ProviderCredentials credentials, string state, string challenge, string redirect) =>
        QueryHelpers.AddQueryString(Authorize, new Dictionary<string, string?>
        {
            ["response_type"] = "code",
            ["client_id"] = credentials.ClientId,
            ["redirect_uri"] = redirect,
            ["scope"] = $"openid email {FilesScope}",
            ["access_type"] = "offline",
            ["prompt"] = "consent select_account",
            ["state"] = state,
            ["code_challenge"] = challenge,
            ["code_challenge_method"] = "S256",
        });

    public async Task<GoogleAnswer> ExchangeAsync(ProviderCredentials credentials, string code, string verifier, string redirect, CancellationToken cancellationToken)
    {
        try
        {
            var (tokens, _) = await PostAsync(new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["code"] = code,
                ["code_verifier"] = verifier,
                ["redirect_uri"] = redirect,
                ["client_id"] = credentials.ClientId,
                ["client_secret"] = credentials.ClientSecret,
            }, cancellationToken).ConfigureAwait(false);
            return tokens is { } answer ? Read(answer) : new GoogleAnswer(null);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or FormatException)
        {
            LogFailed(logger, e);
            return new GoogleAnswer(null);
        }
    }

    public async Task<GoogleTokens?> RefreshAsync(ProviderCredentials credentials, string refreshToken, CancellationToken cancellationToken)
    {
        var (tokens, error) = await PostAsync(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken,
            ["client_id"] = credentials.ClientId,
            ["client_secret"] = credentials.ClientSecret,
        }, cancellationToken).ConfigureAwait(false);
        if (tokens is { } answer && Text(answer, "access_token") is { } access)
        {
            var life = answer.TryGetProperty("expires_in", out var seconds) && seconds.TryGetInt32(out var given) ? given : 3600;
            return new GoogleTokens(access, Text(answer, "refresh_token"), TimeSpan.FromSeconds(life));
        }

        // Only « invalid_grant » means that the access was withdrawn: a wrong secret or an outage never asks the company to reconnect.
        return error == "invalid_grant" ? null : throw new HttpRequestException($"Google did not refresh the access: {error ?? "no reason"}.");
    }

    public async Task RevokeAsync(string refreshToken, CancellationToken cancellationToken)
    {
        using var content = new FormUrlEncodedContent(new Dictionary<string, string> { ["token"] = refreshToken });
        using var response = await client.PostAsync(new Uri(Revoke), content, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
    }

    public void Dispose() => client.Dispose();

    /// <summary>The account of a token answer: refused without a refresh token, « unticked » without the access to the files.</summary>
    internal static GoogleAnswer Read(JsonElement tokens)
    {
        if (Text(tokens, "scope")?.Split(' ').Contains(FilesScope) != true)
        {
            return new GoogleAnswer(null, Unticked: true);
        }

        if (Text(tokens, "refresh_token") is not { } refresh || Text(tokens, "id_token")?.Split('.') is not [_, var payload, _])
        {
            return new GoogleAnswer(null);
        }

        using var claims = JsonDocument.Parse(Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(payload)));
        return Text(claims.RootElement, "sub") is { } subject
            ? new GoogleAnswer(new GoogleGrant(refresh, subject, Text(claims.RootElement, "email") ?? "Google"))
            : new GoogleAnswer(null);
    }

    private async Task<(JsonElement? Tokens, string? Error)> PostAsync(Dictionary<string, string> fields, CancellationToken cancellationToken)
    {
        using var content = new FormUrlEncodedContent(fields);
        using var response = await client.PostAsync(new Uri(Token), content, cancellationToken).ConfigureAwait(false);
        if ((int)response.StatusCode >= 500)
        {
            response.EnsureSuccessStatusCode();
        }

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
        var root = document.RootElement.Clone();
        if (response.IsSuccessStatusCode)
        {
            return (root, null);
        }

        var error = Text(root, "error");
        LogRefused(logger, (int)response.StatusCode, error);
        return (null, error);
    }

    private static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
        && value.GetString() is { Length: > 0 } text ? text : null;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Google refused a token with HTTP {Status}: {Error}.")]
    private static partial void LogRefused(ILogger logger, int status, string? error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Connecting a Google account failed.")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
