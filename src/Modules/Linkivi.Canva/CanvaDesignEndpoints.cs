using Linkivi.Accounts.Contracts;
using Linkivi.Canva.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Linkivi.Canva;

/// <summary>
/// The progress of an export, read by the page of a playlist while it runs (« Préparation · page 2 sur 6 »), and the thumbnails of the fake
/// Canva, mapped only with « Canva:Source » = « Fake » (ADR 0036).
/// </summary>
internal static class CanvaDesignEndpoints
{
    public const string ExportsPath = "/canva/exports";

    public static void Map(IEndpointRouteBuilder endpoints, bool fake)
    {
        endpoints.MapGet(ExportsPath + "/{id:guid}", async (Guid id, ISignedInPerson person, ICanvaDesigns designs, CancellationToken cancellationToken) =>
            person.Organization is not null && (await designs.FindExportsAsync([id], cancellationToken).ConfigureAwait(false)).GetValueOrDefault(id) is { } export
                ? Results.Json(new { state = export.State.ToString().ToLowerInvariant(), done = export.PagesDone, total = export.PageCount })
                : Results.NotFound());
        if (fake)
        {
            endpoints.MapGet(FakeCanvaCatalog.Thumbnails + "/{name}", (string name) =>
                name.EndsWith(".png", StringComparison.Ordinal) && FakeCanvaCatalog.Find(name[..^4]) is { } design
                    ? Results.File(FakeCanvaCatalog.Page(design.Id, 1, thumbnail: true), "image/png")
                    : Results.NotFound());
        }
    }
}
