using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Linkivi.Integrations.Contracts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;

namespace Linkivi.Accounts.Providers;

/// <summary>
/// What a sign-in with a provider remembers in the browser (ADR 0035), in cookies protected by Data Protection, for 10 minutes: the state,
/// the PKCE verifier and the nonce while the person is at the provider; then the identity the provider gave, while they name their company.
/// </summary>
public sealed class ProviderCookies(IDataProtectionProvider protection)
{
    public const string StateCookie = "linkivi.provider";

    public const string IdentityCookie = "linkivi.provider-identity";

    private static readonly TimeSpan Life = TimeSpan.FromMinutes(10);

    private readonly ITimeLimitedDataProtector protector = protection.CreateProtector("Linkivi.Accounts.Provider").ToTimeLimitedDataProtector();

    /// <summary>A new state, nonce and verifier; <paramref name="linkTo"/> is the account to link the identity to, from Mon compte.</summary>
    public ProviderStart Start(HttpContext http, string key, Guid? linkTo, string? returnUrl, bool test = false)
    {
        ArgumentNullException.ThrowIfNull(http);
        var start = new ProviderStart(key, Random(32), Random(32), Random(48), linkTo, returnUrl, test);
        http.Response.Cookies.Append(StateCookie, protector.Protect(JsonSerializer.Serialize(start), Life), StateOptions(http));
        return start;
    }

    /// <summary>What <see cref="Start"/> remembered, when the state sent back is the one given to this browser for this provider; read once.</summary>
    public ProviderStart? Finish(HttpContext http, string key, string? state)
    {
        ArgumentNullException.ThrowIfNull(http);
        var raw = http.Request.Cookies[StateCookie];
        http.Response.Cookies.Delete(StateCookie, StateOptions(http));
        return Read<ProviderStart>(raw) is { } start && state is not null && start.Key == key
            && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(start.State), Encoding.UTF8.GetBytes(state)) ? start : null;
    }

    public void KeepIdentity(HttpContext http, ProviderIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(http);
        http.Response.Cookies.Append(IdentityCookie, protector.Protect(JsonSerializer.Serialize(identity), Life), IdentityOptions(http));
    }

    /// <summary>The identity waiting for « Nom de votre entreprise »; null after 10 minutes, or once the space is created.</summary>
    public ProviderIdentity? Identity(HttpContext http) => Read<ProviderIdentity>(http?.Request.Cookies[IdentityCookie]);

    public static void ForgetIdentity(HttpContext http) => http?.Response.Cookies.Delete(IdentityCookie, IdentityOptions(http));

    /// <summary>The S256 challenge of a verifier (RFC 7636).</summary>
    public static string Challenge(string verifier) => Base64UrlTextEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));

    private T? Read<T>(string? raw)
        where T : class
    {
        if (raw is null)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(protector.Unprotect(raw));
        }
        catch (Exception e) when (e is CryptographicException or JsonException or FormatException)
        {
            return null;
        }
    }

    private static string Random(int bytes) => Base64UrlTextEncoder.Encode(RandomNumberGenerator.GetBytes(bytes));

    private static CookieOptions StateOptions(HttpContext http) => new()
    {
        HttpOnly = true,
        Secure = http.Request.IsHttps,
        SameSite = SameSiteMode.Lax,
        Path = "/login/provider",
        MaxAge = Life,
        IsEssential = true,
    };

    private static CookieOptions IdentityOptions(HttpContext http) => new()
    {
        HttpOnly = true,
        Secure = http.Request.IsHttps,
        SameSite = SameSiteMode.Lax,
        Path = "/signup/provider",
        MaxAge = Life,
        IsEssential = true,
    };
}

/// <summary>A sign-in under way at a provider.</summary>
public sealed record ProviderStart(string Key, string State, string Nonce, string Verifier, Guid? LinkTo, string? ReturnUrl, bool Test = false);
