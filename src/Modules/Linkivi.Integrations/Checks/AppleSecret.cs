using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Linkivi.Integrations.Contracts;
using Microsoft.AspNetCore.WebUtilities;

namespace Linkivi.Integrations.Checks;

/// <summary>
/// The client secret Apple asks for (ADR 0035): a token signed in ES256 with the private key (.p8), made for each exchange and valid
/// 5 minutes, so there is nothing to renew.
/// </summary>
internal static class AppleSecret
{
    public const string Audience = "https://appleid.apple.com";

    private static readonly TimeSpan Life = TimeSpan.FromMinutes(5);

    /// <summary>True when the text is a private key Linkivi can sign with.</summary>
    public static bool IsKey(string pem)
    {
        using var key = ECDsa.Create();
        try
        {
            key.ImportFromPem(pem);
            return key.KeySize == 256;
        }
        catch (Exception e) when (e is ArgumentException or CryptographicException)
        {
            return false;
        }
    }

    /// <summary>The signed token; null when the key cannot be read.</summary>
    public static string? Create(ProviderCredentials credentials, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(credentials);
        if (!IsKey(credentials.ClientSecret))
        {
            return null;
        }

        using var key = ECDsa.Create();
        key.ImportFromPem(credentials.ClientSecret);
        var header = Encode(new Dictionary<string, object> { ["alg"] = "ES256", ["kid"] = credentials.KeyId ?? "" });
        var payload = Encode(new Dictionary<string, object>
        {
            ["iss"] = credentials.TeamId ?? "",
            ["iat"] = now.ToUnixTimeSeconds(),
            ["exp"] = now.Add(Life).ToUnixTimeSeconds(),
            ["aud"] = Audience,
            ["sub"] = credentials.ClientId,
        });
        var signed = $"{header}.{payload}";
        var signature = key.SignData(Encoding.ASCII.GetBytes(signed), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return $"{signed}.{Base64UrlTextEncoder.Encode(signature)}";
    }

    private static string Encode(Dictionary<string, object> part) => Base64UrlTextEncoder.Encode(JsonSerializer.SerializeToUtf8Bytes(part));
}
