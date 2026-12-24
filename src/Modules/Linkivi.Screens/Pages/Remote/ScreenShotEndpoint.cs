using System.Globalization;
using Linkivi.Organizations.Contracts;
using Linkivi.Screens.Remote;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Localization;

namespace Linkivi.Screens.Pages.Remote;

/// <summary>
/// « Voir l'aperçu » (ecrans.md, rule 58): asks the device for one image, waits for it and hands it on. The time it was taken comes with it,
/// at the company's time; a refusal comes with its reason, ready to show.
/// </summary>
internal static class ScreenShotEndpoint
{
    /// <summary>« 14:02:31 », when the image arrived.</summary>
    public const string TimeHeader = "X-Taken-At";

    public static void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/screens/{id:guid}/shot", async (
            Guid id, ScreenRemote remote, ScreenAccess access, IOrganizationDirectory organizations, IAntiforgery antiforgery, TimeProvider clock,
            IStringLocalizer<RemoteText> t, HttpContext http, CancellationToken cancellationToken) =>
        {
            if (!access.CanView)
            {
                return Results.Unauthorized();
            }

            if (!await antiforgery.IsRequestValidAsync(http).ConfigureAwait(false))
            {
                return Results.BadRequest();
            }

            http.Response.Headers.CacheControl = "no-store";
            var shot = await remote.ShotAsync(id, cancellationToken).ConfigureAwait(false);
            if (shot is not { Outcome: ShotOutcome.Taken })
            {
                var reason = shot?.Outcome switch
                {
                    ShotOutcome.Unsupported => "ShotUnsupported",
                    ShotOutcome.Late => "ShotLate",
                    ShotOutcome.Failed => "ShotFailed",
                    _ => "ShotGone",
                };
                return Results.Json(new { message = t[reason].Value }, statusCode: StatusCodes.Status409Conflict);
            }

            var zone = ScreenFormat.Zone((await organizations.CurrentAsync(cancellationToken).ConfigureAwait(false))?.TimeZone);
            http.Response.Headers[TimeHeader] = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), zone).ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            http.Response.Headers.XContentTypeOptions = "nosniff";
            return Results.Bytes(shot.Image, "image/jpeg");
        });
}
