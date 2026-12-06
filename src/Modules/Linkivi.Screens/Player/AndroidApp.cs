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
internal static class AndroidApp
{
    public const string Path = "/android";

    public const string ContentType = "application/vnd.android.package-archive";

    /// <summary>The APK put on the server, or null when there is none yet.</summary>
    public static FileInfo? Apk(IConfiguration configuration) =>
        configuration["Android:Apk"] is { Length: > 0 } apk && File.Exists(apk) ? new FileInfo(apk) : null;

    public static void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet(Path, (IConfiguration configuration) =>
            Apk(configuration) is { } apk
                ? Results.File(apk.FullName, ContentType, "Linkivi.apk")
                : Results.NotFound())
            .AllowAnonymous()
            .WithMetadata(WithoutSignedInPerson.Instance)
            .ExcludeFromDescription();
}
