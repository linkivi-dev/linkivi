using System.Security.Cryptography;
using System.Text;

namespace Linkivi.Feeds.Contracts;

/// <summary>The address of a feed as the contents keep it (applications.md, rule 48).</summary>
public static class FeedAddress
{
    public const int MaxLength = 500;

    /// <summary>The address, trimmed, when it is an absolute http or https address of 500 characters at most; null otherwise.</summary>
    public static string? Normalize(string? address)
    {
        var trimmed = address?.Trim();
        return !string.IsNullOrEmpty(trimmed) && trimmed.Length <= MaxLength && Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) && !string.IsNullOrEmpty(uri.Host)
            ? trimmed
            : null;
    }

    /// <summary>The key of a feed in the player's addresses: it names the feed without showing its address.</summary>
    public static string KeyOf(string address) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(address)))[..32];
}
