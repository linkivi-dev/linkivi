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

    public static void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet(Path, (IConfiguration configuration) =>
            configuration["Android:Apk"] is { Length: > 0 } apk && File.Exists(apk)
                ? Results.File(apk, ContentType, "Linkivi.apk")
                : Results.NotFound())
            .AllowAnonymous()
            .WithMetadata(WithoutSignedInPerson.Instance)
            .ExcludeFromDescription();
}
