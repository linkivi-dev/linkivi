using System.IO.Compression;
using System.Text.RegularExpressions;
using Linkivi.Accounts.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;

namespace Linkivi.Screens.Player;

/// <summary>
/// The Android TV app, downloaded at « /android » (players.md, rule 27; ADR 0023). The signed APK is put on the server by hand;
/// its path is the setting <c>Android:Apk</c>. Without it, the address answers « not found ».
/// </summary>
internal static partial class AndroidApp
{
    public const string Path = "/android";

    public const string ContentType = "application/vnd.android.package-archive";

    /// <summary>The APK put on the server, or null when there is none yet.</summary>
    public static FileInfo? Apk(IConfiguration configuration) =>
        configuration["Android:Apk"] is { Length: > 0 } apk && File.Exists(apk) ? new FileInfo(apk) : null;

    /// <summary>
    /// The version written by the CI into the APK (« assets/version.txt », such as « 1.0.181 »), so that the person knows which app
    /// they download; null for an APK built elsewhere or unreadable.
    /// </summary>
    public static string? VersionOf(FileInfo apk)
    {
        ArgumentNullException.ThrowIfNull(apk);
        try
        {
            using var zip = ZipFile.OpenRead(apk.FullName);
            if (zip.GetEntry("assets/version.txt") is not { Length: < 64 } entry)
            {
                return null;
            }

            using var reader = new StreamReader(entry.Open());
            var version = reader.ReadToEnd().Trim();
            return VersionPattern().IsMatch(version) ? version : null;
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    /// <summary>The name of the downloaded file, with the version when it is known: « Linkivi-1.0.181.apk ».</summary>
    public static string FileName(FileInfo apk) => VersionOf(apk) is { } version ? $"Linkivi-{version}.apk" : "Linkivi.apk";

    /// <summary>The app asks it once a day to offer its own update outside Google Play (players.md, rule 27 bis).</summary>
    public const string VersionPath = "/android/version";

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(Path, (IConfiguration configuration) =>
            Apk(configuration) is { } apk
                ? Results.File(apk.FullName, ContentType, FileName(apk))
                : Results.NotFound())
            .AllowAnonymous()
            .WithMetadata(WithoutSignedInPerson.Instance)
            .ExcludeFromDescription();
        endpoints.MapGet(VersionPath, (IConfiguration configuration) =>
            Apk(configuration) is { } apk && VersionOf(apk) is { } version
                ? Results.Json(new { version, size = apk.Length })
                : Results.NotFound())
            .AllowAnonymous()
            .WithMetadata(WithoutSignedInPerson.Instance)
            .ExcludeFromDescription();
    }

    [GeneratedRegex(@"^\d+(\.\d+){1,3}$")]
    private static partial Regex VersionPattern();
}
