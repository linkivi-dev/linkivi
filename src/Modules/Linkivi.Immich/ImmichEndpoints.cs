using Linkivi.Accounts.Contracts;
using Linkivi.Immich.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Linkivi.Immich;

/// <summary>
/// The progress of a copy, followed by the lists (applications.md, rule 112), and the thumbnails, previews and videos of the tab « Immich » (medias.md, rule 24): only to a member of the organization, read from its server
/// by Linkivi with its key, never by the browser on the Immich server, and never kept.
/// </summary>
internal static class ImmichEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(IImmichCopies.ProgressPath + "/{id:guid}", async (Guid id, IImmichCopies copies, CancellationToken cancellationToken) =>
            (await copies.FindAsync([id], cancellationToken).ConfigureAwait(false)).TryGetValue(id, out var copy)
                ? Results.Json(new { state = copy.State.ToString().ToLowerInvariant(), done = copy.Done, total = Math.Max(copy.Done, copy.Total) })
                : Results.NotFound());
        endpoints.MapGet(IImmichAlbums.FilePath + "/{id:guid}", async (Guid id, string? size, ISignedInPerson person, IImmichAlbums albums, HttpContext http,
            CancellationToken cancellationToken) =>
        {
            var shown = size switch { "preview" => ImmichShown.Preview, "video" => ImmichShown.Video, _ => ImmichShown.Thumbnail };
            var range = shown == ImmichShown.Video ? http.Request.Headers.Range.ToString() : "";
            if (person.Organization is null
                || await albums.ShowAsync(id.ToString(), shown, range.Length == 0 ? null : range, cancellationToken).ConfigureAwait(false) is not { } file)
            {
                return Results.NotFound();
            }

            await using (file.ConfigureAwait(false))
            {
                var response = http.Response;
                response.StatusCode = file.Range is null ? StatusCodes.Status200OK : StatusCodes.Status206PartialContent;
                response.ContentType = file.ContentType;
                response.ContentLength = file.Length;
                response.Headers.CacheControl = "private, max-age=3600";
                response.Headers.XContentTypeOptions = "nosniff";
                if (shown == ImmichShown.Video)
                {
                    response.Headers.AcceptRanges = "bytes";
                }

                if (file.Range is not null)
                {
                    response.Headers.ContentRange = file.Range;
                }

                await file.Content.CopyToAsync(response.Body, cancellationToken).ConfigureAwait(false);
                return Results.Empty;
            }
        });
    }
}
