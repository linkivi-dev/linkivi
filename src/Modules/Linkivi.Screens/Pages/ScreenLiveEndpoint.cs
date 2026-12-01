using Linkivi.Organizations.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Localization;

namespace Linkivi.Screens.Pages;

/// <summary>
/// The state of the screens, read every few seconds by the open Screens page (rule 8, demande du 2026-12-01):
/// the texts come ready to show, in the person's language.
/// </summary>
internal static class ScreenLiveEndpoint
{
    public const string Path = "/screens/live";

    public static void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet(Path, async (
            ScreenAccess access, ScreenPublishing publishing, IOrganizationDirectory organizations, TimeProvider clock,
            IStringLocalizer<ScreenText> t, CancellationToken cancellationToken) =>
        {
            if (!access.CanView)
            {
                return Results.Unauthorized();
            }

            var zone = ScreenFormat.Zone((await organizations.CurrentAsync(cancellationToken).ConfigureAwait(false))?.TimeZone);
            var now = clock.GetUtcNow();
            var screens = await publishing.LiveAsync(cancellationToken).ConfigureAwait(false);
            return Results.Json(new
            {
                summary = ScreenFormat.Summary(screens.Select(s => s.State).ToList(), t),
                screens = screens.Select(s => new
                {
                    id = s.Id,
                    offline = s.State == ScreenState.Offline,
                    state = ScreenFormat.Label(s.State, t),
                    @class = ScreenFormat.Class(s.State),
                    contact = ScreenFormat.Line(s.Device, now, zone, t),
                }),
            });
        });
}
