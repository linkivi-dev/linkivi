using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Linkivi.Playlists.Picked;

/// <summary>What the rows « Préparation » read while files are copied and converted (applications.md, rule 135).</summary>
internal static class PickedEndpoints
{
    public const string Path = "/playlists/picked";

    public static void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet(Path + "/{ids}", async (string ids, PlaylistAccess access, PickedFiles files, CancellationToken cancellationToken) =>
        {
            if (!access.CanView)
            {
                return Results.NotFound();
            }

            var wanted = ids.Split(',').Take(SlideshowSettings.MaxMedia).Select(id => Guid.TryParse(id, out var file) ? file : Guid.Empty).ToList();
            var (done, converting, percent) = await files.ProgressAsync(wanted, cancellationToken).ConfigureAwait(false);
            return Results.Ok(new { done, converting, percent });
        }).RequireAuthorization();
}
