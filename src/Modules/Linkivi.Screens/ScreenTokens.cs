using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace Linkivi.Screens;

/// <summary>Codes, secrets and their hashes (ADR 0010).</summary>
internal static class ScreenTokens
{
    public const int CodeLength = 6;

    /// <summary>Six digits, the first one never 0 so that the code reads the same everywhere.</summary>
    public static string NewCode() => RandomNumberGenerator.GetInt32(100_000, 1_000_000).ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>32 random bytes: the secret of a pairing request, then the screen's token.</summary>
    public static string NewSecret() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    public static string Hash(string secret) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));

    /// <summary>What the person typed, without spaces: « 482 913 » is « 482913 ».</summary>
    public static string? Normalize(string? typed)
    {
        var digits = new string((typed ?? "").Where(c => !char.IsWhiteSpace(c)).ToArray());
        return digits.Length == CodeLength && digits.All(char.IsAsciiDigit) ? digits : null;
    }
}

/// <summary>
/// What a screen must show, as one short value: its name (neutral screen), its playlist, the
/// playlist's published revision and the turn of a portrait screen. It changes whenever the device has something new to show (rule 13).
/// </summary>
internal static class ScreenRevision
{
    /// <summary>A landscape screen keeps the revision it had before screens had a format.</summary>
    public static string Of(string name, Guid? playlistId, int? publishedRevision, ScreenShape shape) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"{name}\n{playlistId:N}\n{publishedRevision}{(shape.Degrees == 0 ? "" : $"\n{shape.Degrees}")}")))[..16];
}
