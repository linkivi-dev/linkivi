using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Linkivi.Canva;

/// <summary>
/// Canva Connect on the web (ADR 0034): authorization with PKCE, the code exchanged for tokens with the client's secret, then who the account
/// is. Never tried with a real account yet (verifications-reelles.md).
/// </summary>
internal sealed partial class WebCanvaProvider : ICanvaProvider, IDisposable
{
    private const string Authorize = "https://www.canva.com/api/oauth/authorize";

    private const string Api = "https://api.canva.com/rest/v1";

    private const string Scopes = "design:meta:read design:content:read profile:read";

    private readonly HttpClient client;
    private readonly CanvaOptions options;
    private readonly ILogger<WebCanvaProvider> logger;

    public WebCanvaProvider(IOptions<CanvaOptions> options, ILogger<WebCanvaProvider> logger)
    {
        this.options = options.Value;
        this.logger = logger;
        client = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
        {
            Timeout = TimeSpan.FromSeconds(Math.Max(1, this.options.TimeoutSeconds)),
        };
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
    }

    public bool IsReady => !string.IsNullOrWhiteSpace(options.ClientId) && !string.IsNullOrWhiteSpace(options.ClientSecret);

    public string AuthorizeAddress(string state, string challenge, string redirect) =>
        $"{Authorize}?code_challenge_method=s256&response_type=code&client_id={Uri.EscapeDataString(options.ClientId ?? "")}"
        + $"&scope={Uri.EscapeDataString(Scopes)}&redirect_uri={Uri.EscapeDataString(redirect)}&state={Uri.EscapeDataString(state)}&code_challenge={challenge}";

    public async Task<CanvaGrant?> ExchangeAsync(string code, string verifier, string redirect, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{Api}/oauth/token")
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "authorization_code",
                    ["code"] = code,
                    ["code_verifier"] = verifier,
                    ["redirect_uri"] = redirect,
                }),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{options.ClientId}:{options.ClientSecret}")));
            using var tokens = await ReadAsync(request, cancellationToken).ConfigureAwait(false);
            if (tokens is null || Text(tokens.RootElement, "access_token") is not { } access || Text(tokens.RootElement, "refresh_token") is not { } refresh)
            {
                return null;
            }

            using var me = await GetAsync("/users/me", access, cancellationToken).ConfigureAwait(false);
            using var profile = await GetAsync("/users/me/profile", access, cancellationToken).ConfigureAwait(false);
            if (me is null || !me.RootElement.TryGetProperty("team_user", out var user) || Text(user, "user_id") is not { } userId)
            {
                return null;
            }

            var name = profile is not null && profile.RootElement.TryGetProperty("profile", out var p) ? Text(p, "display_name") : null;
            return new CanvaGrant(refresh, userId, Text(user, "team_id") ?? "", name ?? "Canva");
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            LogFailed(logger, e);
            return null;
        }
    }

    public async Task RevokeAsync(string refreshToken, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{Api}/oauth/revoke")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = options.ClientId ?? "",
                ["client_secret"] = options.ClientSecret ?? "",
                ["token"] = refreshToken,
            }),
        };
        using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
    }

    public void Dispose() => client.Dispose();

    private Task<JsonDocument?> GetAsync(string path, string access, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, Api + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
        return ReadAsync(request, cancellationToken, dispose: true);
    }

    private async Task<JsonDocument?> ReadAsync(HttpRequestMessage request, CancellationToken cancellationToken, bool dispose = false)
    {
        try
        {
            using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                LogRefused(logger, request.RequestUri?.AbsolutePath, (int)response.StatusCode);
                return null;
            }

            var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using (stream.ConfigureAwait(false))
            {
                return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            if (dispose)
            {
                request.Dispose();
            }
        }
    }

    private static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
        && value.GetString() is { Length: > 0 } text ? text : null;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Canva refused {Path} with HTTP {Status}.")]
    private static partial void LogRefused(ILogger logger, string? path, int status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Connecting a Canva account failed.")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
