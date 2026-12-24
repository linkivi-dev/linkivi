using Linkivi.Screens.Updates;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace Linkivi.Screens.Pages.Updates;

/// <summary>The panel of the updates, closed from any page (ecrans.md, rule 66).</summary>
internal static class UpdateTrayEndpoint
{
    public const string Path = "/settings/updates/close";

    public static void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost(Path, async ([FromForm] string? returnUrl, PlayerUpdates updates, CancellationToken cancellationToken) =>
        {
            await updates.CloseAsync(cancellationToken);
            return Results.LocalRedirect(returnUrl is ['/', not ('/' or '\\'), ..] ? returnUrl : UpdateWords.Path);
        }).ExcludeFromDescription();
}
