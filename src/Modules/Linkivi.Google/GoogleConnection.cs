using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;

namespace Linkivi.Google;

/// <summary>
/// The 10 minutes between « Continuer avec Google » and Google's answer (ADR 0043): the state and the PKCE verifier in a protected cookie,
/// tied to the organization. The cookie is read once.
/// </summary>
internal sealed class GoogleConnection(IDataProtectionProvider protection)
{
    public const string Cookie = "linkivi.google";

    private static readonly TimeSpan Life = TimeSpan.FromMinutes(10);

    private readonly ITimeLimitedDataProtector protector = protection.CreateProtector("Linkivi.Google.Connect").ToTimeLimitedDataProtector();

    /// <summary>Remembers a new state and verifier for the organization; returns the state and the challenge to send to Google.</summary>
    public (string State, string Challenge) Start(HttpContext http, Guid organization)
    {
        var state = Base64UrlTextEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        var verifier = Base64UrlTextEncoder.Encode(RandomNumberGenerator.GetBytes(48));
        http.Response.Cookies.Append(Cookie, protector.Protect(string.Join('\n', state, verifier, organization.ToString("N")), Life), Options(http));
        return (state, Challenge(verifier));
    }

    /// <summary>The verifier, when the state Google sent back is the one given to this browser for this organization; null otherwise.</summary>
    public string? Finish(HttpContext http, string? state, Guid organization)
    {
        var raw = http.Request.Cookies[Cookie];
        http.Response.Cookies.Delete(Cookie, Options(http));
        if (raw is null || state is null)
        {
            return null;
        }

        string payload;
        try
        {
            payload = protector.Unprotect(raw);
        }
        catch (CryptographicException)
        {
            return null;
        }

        return payload.Split('\n') is [var expected, var verifier, var owner]
            && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(state))
            && owner == organization.ToString("N") ? verifier : null;
    }

    /// <summary>The S256 challenge of a verifier (RFC 7636).</summary>
    public static string Challenge(string verifier) => Base64UrlTextEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));

    private static CookieOptions Options(HttpContext http) => new()
    {
        HttpOnly = true,
        Secure = http.Request.IsHttps,
        SameSite = SameSiteMode.Lax,
        Path = "/google",
        MaxAge = Life,
        IsEssential = true,
    };
}
