using System.Net.Http.Headers;
using System.Text.Json;
using Linkivi.Integrations.Checks;
using Linkivi.Integrations.Contracts;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;

namespace Linkivi.Integrations.SignIn;

/// <summary>
/// The real providers (ADR 0035): the code exchanged at the token address, server to server, then the identity read from the identity token or
/// the provider's profile address. Never tried with real accounts yet (verifications-reelles.md).
/// </summary>
internal sealed partial class WebIdentityExchange(IHttpClientFactory clients, TimeProvider clock, ILogger<WebIdentityExchange> logger)
    : IIdentityExchange
{
    /// <summary>The name of the HTTP client: the tests give it a simulated handler.</summary>
    public const string Client = "Linkivi.Integrations.SignIn";

    /// <summary>The HTTP client of the added providers: it connects only to public addresses (administration.md, rule 17).</summary>
    public const string Guarded = "Linkivi.Integrations.Added";

    public string AuthorizeAddress(ShippedProvider provider, SignInRecipe recipe, ProviderCredentials credentials, SignInStart start)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(credentials);
        ArgumentNullException.ThrowIfNull(start);
        var query = new Dictionary<string, string?>
        {
            ["client_id"] = credentials.ClientId,
            ["redirect_uri"] = start.Callback,
            ["response_type"] = "code",
            ["scope"] = recipe.Scopes,
            ["state"] = start.State,
        };
        if (recipe.Nonce)
        {
            query["nonce"] = start.Nonce;
        }

        if (recipe.Pkce)
        {
            query["code_challenge"] = start.Challenge;
            query["code_challenge_method"] = "S256";
        }

        if (recipe.FormPost)
        {
            query["response_mode"] = "form_post";
        }

        return QueryHelpers.AddQueryString(recipe.Authorize, query);
    }

    public async Task<ProviderIdentity?> ExchangeAsync(
        ShippedProvider provider, SignInRecipe recipe, ProviderCredentials credentials, SignInAnswer answer, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(credentials);
        ArgumentNullException.ThrowIfNull(answer);
        var secret = provider.IsApple ? AppleSecret.Create(credentials, clock.GetUtcNow()) : credentials.ClientSecret;
        if (secret is null)
        {
            return null;
        }

        var fields = new Dictionary<string, string> { ["grant_type"] = "authorization_code", ["code"] = answer.Code, ["redirect_uri"] = answer.Callback };
        if (recipe.Pkce)
        {
            fields["code_verifier"] = answer.Verifier;
        }

        try
        {
            using var request = TokenRequest.Build(provider, credentials.ClientId, secret, fields);
            var http = clients.CreateClient(recipe.Guarded ? Guarded : Client);
            using var tokens = await SendAsync(http, request, cancellationToken).ConfigureAwait(false);
            if (tokens is null)
            {
                return null;
            }

            var access = IdToken.Text(tokens.RootElement, "access_token");
            return recipe.Source switch
            {
                IdentitySource.IdToken => await FromIdTokenAsync(http, provider, recipe, credentials, answer, tokens.RootElement, cancellationToken).ConfigureAwait(false),
                IdentitySource.UserInfo when access is not null => await FromUserInfoAsync(http, provider, recipe, access, cancellationToken).ConfigureAwait(false),
                IdentitySource.GitHub when access is not null => await FromGitHubAsync(http, provider, recipe, access, cancellationToken).ConfigureAwait(false),
                IdentitySource.Facebook when access is not null => await FromFacebookAsync(http, provider, recipe, access, cancellationToken).ConfigureAwait(false),
                IdentitySource.Fields when access is not null => await FromFieldsAsync(http, provider, recipe, access, cancellationToken).ConfigureAwait(false),
                _ => null,
            };
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            LogFailed(logger, provider.Key, e);
            return null;
        }
    }

    private async Task<ProviderIdentity?> FromIdTokenAsync(HttpClient http, ShippedProvider provider, SignInRecipe recipe, ProviderCredentials credentials,
        SignInAnswer answer, JsonElement tokens, CancellationToken cancellationToken)
    {
        if (IdToken.Text(tokens, "id_token") is not { } token
            || IdToken.Read(token, credentials.ClientId, recipe.Nonce ? answer.Nonce : null, recipe.Issuers, clock.GetUtcNow()) is not { } claims)
        {
            LogRefusedToken(logger, provider.Key);
            return null;
        }

        // Microsoft gives no « email_verified »: only the optional claim « xms_edov » says the domain of the address is verified.
        var verified = IdToken.Flag(claims, "email_verified") || IdToken.Flag(claims, "xms_edov");
        var identity = new ProviderIdentity(provider.Key, IdToken.Text(claims, "sub")!, IdToken.Text(claims, "email"), verified,
            IdToken.Text(claims, "name") ?? AppleName(answer.User) ?? JoinName(IdToken.Text(claims, "given_name"), IdToken.Text(claims, "family_name")));

        // An added provider may keep the address for « userinfo »: read there, for the same person only.
        if (identity.Email is null && recipe.Guarded && recipe.Profile is { } userInfo && IdToken.Text(tokens, "access_token") is { } access
            && await FromUserInfoAsync(http, provider, recipe with { Profile = userInfo }, access, cancellationToken).ConfigureAwait(false) is { } more
            && more.Subject == identity.Subject)
        {
            return identity with { Email = more.Email, EmailVerified = more.EmailVerified, Name = identity.Name ?? more.Name };
        }

        return identity;
    }

    /// <summary>An added OAuth 2.0 provider: the fields the team named in its profile; no « e-mail vérifié » field, never verified.</summary>
    private async Task<ProviderIdentity?> FromFieldsAsync(HttpClient http, ShippedProvider provider, SignInRecipe recipe, string access, CancellationToken cancellationToken)
    {
        using var profile = await GetAsync(http, recipe.Profile!, access, cancellationToken).ConfigureAwait(false);
        if (profile is null || recipe.Fields is not { } fields || ProfileField.Text(profile.RootElement, fields.Id) is not { } subject)
        {
            return null;
        }

        return new ProviderIdentity(provider.Key, subject, ProfileField.Text(profile.RootElement, fields.Email),
            fields.Verified is { } verified && ProfileField.Flag(profile.RootElement, verified),
            fields.Name is { } name ? ProfileField.Text(profile.RootElement, name) : null);
    }

    private async Task<ProviderIdentity?> FromUserInfoAsync(HttpClient http, ShippedProvider provider, SignInRecipe recipe, string access, CancellationToken cancellationToken)
    {
        using var user = await GetAsync(http, recipe.Profile!, access, cancellationToken).ConfigureAwait(false);
        return user is not null && IdToken.Text(user.RootElement, "sub") is { } subject
            ? new ProviderIdentity(provider.Key, subject, IdToken.Text(user.RootElement, "email"), IdToken.Flag(user.RootElement, "email_verified"),
                IdToken.Text(user.RootElement, "name") ?? JoinName(IdToken.Text(user.RootElement, "given_name"), IdToken.Text(user.RootElement, "family_name")))
            : null;
    }

    private async Task<ProviderIdentity?> FromGitHubAsync(HttpClient http, ShippedProvider provider, SignInRecipe recipe, string access, CancellationToken cancellationToken)
    {
        using var user = await GetAsync(http, recipe.Profile!, access, cancellationToken).ConfigureAwait(false);
        if (user is null || !user.RootElement.TryGetProperty("id", out var id) || id.ValueKind != JsonValueKind.Number)
        {
            return null;
        }

        using var emails = await GetAsync(http, recipe.Profile + "/emails", access, cancellationToken).ConfigureAwait(false);
        var primary = emails?.RootElement.ValueKind == JsonValueKind.Array
            ? emails.RootElement.EnumerateArray().FirstOrDefault(e => e.TryGetProperty("primary", out var p) && p.ValueKind == JsonValueKind.True)
            : default;
        return new ProviderIdentity(provider.Key, id.GetRawText(), primary.ValueKind == JsonValueKind.Object ? IdToken.Text(primary, "email") : null,
            primary.ValueKind == JsonValueKind.Object && IdToken.Flag(primary, "verified"),
            IdToken.Text(user.RootElement, "name") ?? IdToken.Text(user.RootElement, "login"));
    }

    private async Task<ProviderIdentity?> FromFacebookAsync(HttpClient http, ShippedProvider provider, SignInRecipe recipe, string access, CancellationToken cancellationToken)
    {
        using var me = await GetAsync(http, recipe.Profile!, access, cancellationToken).ConfigureAwait(false);
        return me is not null && IdToken.Text(me.RootElement, "id") is { } id
            ? new ProviderIdentity(provider.Key, id, IdToken.Text(me.RootElement, "email"), EmailVerified: false, IdToken.Text(me.RootElement, "name"))
            : null;
    }

    private Task<JsonDocument?> GetAsync(HttpClient http, string address, string access, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
        return SendAsync(http, request, cancellationToken, dispose: true);
    }

    private async Task<JsonDocument?> SendAsync(HttpClient http, HttpRequestMessage request, CancellationToken cancellationToken, bool dispose = false)
    {
        try
        {
            using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                LogRefused(logger, request.RequestUri?.Host, (int)response.StatusCode);
                return null;
            }

            var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
            if (document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("error", out _))
            {
                LogRefused(logger, request.RequestUri?.Host, (int)response.StatusCode);
                document.Dispose();
                return null;
            }

            return document;
        }
        finally
        {
            if (dispose)
            {
                request.Dispose();
            }
        }
    }

    /// <summary>The name Apple posts once, at the first authorization: <c>{"name":{"firstName":…,"lastName":…}}</c>.</summary>
    private static string? AppleName(string? user)
    {
        if (string.IsNullOrWhiteSpace(user))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(user);
            return document.RootElement.TryGetProperty("name", out var name)
                ? JoinName(IdToken.Text(name, "firstName"), IdToken.Text(name, "lastName"))
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? JoinName(string? first, string? last) =>
        string.Join(' ', new[] { first, last }.Where(n => !string.IsNullOrWhiteSpace(n))) is { Length: > 0 } joined ? joined : null;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Signing in with {Key} failed.")]
    private static partial void LogFailed(ILogger logger, string key, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Host} refused a sign-in request with HTTP {Status}.")]
    private static partial void LogRefused(ILogger logger, string? host, int status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The identity token of {Key} was refused (issuer, audience, nonce or expiration).")]
    private static partial void LogRefusedToken(ILogger logger, string key);
}
