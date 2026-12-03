using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Localization;

namespace Linkivi.Screens.Pages;

/// <summary>
/// The code of « Connecter un écran » checked at its 6th digit (rule 3), read by screens.js: the message comes ready to show,
/// in the person's language, with the device and its size when the device gave them (rule 3 bis).
/// </summary>
internal static class ScreenCodeEndpoint
{
    public const string Path = "/screens/code";

    public static void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet(Path, async (string? value, ScreenAccess access, ScreenConnection connection, IStringLocalizer<ScreenText> t, CancellationToken cancellationToken) =>
        {
            if (!access.CanEdit)
            {
                return Results.Unauthorized();
            }

            var check = await connection.CheckAsync(value, cancellationToken).ConfigureAwait(false);
            if (!check.Found)
            {
                return Results.Json(new { found = false, title = t[check.TooMany ? "TooManyCodes" : "CodeRefused"].Value, detail = check.TooMany ? "" : t["CodeRefusedHint"].Value });
            }

            return Results.Json(new { found = true, title = t["CodeFound"].Value, detail = Describe(check, t), portrait = check.Portrait });
        });

    /// <summary>« Navigateur · 1080 × 1920 », what is known of it, or nothing.</summary>
    public static string Describe(CodeCheck check, IStringLocalizer<ScreenText> t) =>
        string.Join(" · ", new[]
        {
            check.Device is { } device ? t["Device_" + device].Value : null,
            check.Width is { } width && check.Height is { } height ? $"{width} × {height}" : null,
        }.OfType<string>());
}
