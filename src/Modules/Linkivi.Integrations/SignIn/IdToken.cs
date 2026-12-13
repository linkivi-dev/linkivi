using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;

namespace Linkivi.Integrations.SignIn;

/// <summary>
/// Reads an identity token received directly from the provider's token address over HTTPS: its signature need not be checked (OpenID
/// Connect Core, § 3.1.3.7; ADR 0035), but its issuer, audience, nonce and expiration are.
/// </summary>
internal static class IdToken
{
    /// <summary>The clocks of Linkivi and of the provider may differ that much.</summary>
    public static readonly TimeSpan Skew = TimeSpan.FromMinutes(5);

    /// <summary>The claims of the token; null when it cannot be read or is not for this client, this nonce, now.</summary>
    public static JsonElement? Read(string token, string audience, string? nonce, IReadOnlyList<string> issuers, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(issuers);
        if (Payload(token) is not { ValueKind: JsonValueKind.Object } claims)
        {
            return null;
        }

        var audienceOk = claims.TryGetProperty("aud", out var aud) && (aud.ValueKind == JsonValueKind.String
            ? aud.GetString() == audience
            : aud.ValueKind == JsonValueKind.Array && aud.EnumerateArray().Any(a => a.ValueKind == JsonValueKind.String && a.GetString() == audience));
        var expires = claims.TryGetProperty("exp", out var exp) && exp.TryGetInt64(out var seconds) ? DateTimeOffset.FromUnixTimeSeconds(seconds) : (DateTimeOffset?)null;
        var nonceOk = nonce is null || Text(claims, "nonce") == nonce;
        var issuer = Text(claims, "iss");
        var issuerOk = issuers.Count == 0 || issuers.Any(i => i.Replace("{tid}", Text(claims, "tid") ?? "\n", StringComparison.Ordinal) == issuer);
        return audienceOk && expires is { } end && end + Skew > now && nonceOk && issuerOk && Text(claims, "sub") is not null ? claims : null;
    }

    /// <summary>True for a JSON true, or for « true » as a string (Apple, and Google's examples).</summary>
    public static bool Flag(JsonElement claims, string name) =>
        claims.TryGetProperty(name, out var value) && (value.ValueKind == JsonValueKind.True
            || (value.ValueKind == JsonValueKind.String && string.Equals(value.GetString(), "true", StringComparison.OrdinalIgnoreCase)));

    public static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
        && value.GetString() is { Length: > 0 } text ? text : null;

    private static JsonElement? Payload(string token)
    {
        var parts = token.Split('.');
        if (parts.Length != 3)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(Base64UrlTextEncoder.Decode(parts[1]));
            return document.RootElement.Clone();
        }
        catch (Exception e) when (e is JsonException or FormatException)
        {
            return null;
        }
    }
}
