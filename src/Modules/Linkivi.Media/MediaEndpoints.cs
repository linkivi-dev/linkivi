using Linkivi.Media.Storage;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;

namespace Linkivi.Media;

/// <summary>
/// The files of the media, to the members of their organization only (spec medias.md, rule 7). A video is read in pieces, as browsers do;
/// « ?download » saves the file under the media's name (rule 13); « /film » is the images of a video for the clip bar (ADR 0018).
/// The browser keeps them but asks again each time, so that a removed member reads nothing more (ADR 0009).
/// </summary>
internal static class MediaEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/media/{id:guid}", (Guid id, MediaDbContext db, IMediaStorage storage, HttpContext http, CancellationToken cancellationToken) =>
            ServeAsync(id, Part.File, db, storage, http, cancellationToken));
        endpoints.MapGet("/media/{id:guid}/thumbnail", (Guid id, MediaDbContext db, IMediaStorage storage, HttpContext http, CancellationToken cancellationToken) =>
            ServeAsync(id, Part.Thumbnail, db, storage, http, cancellationToken));
        endpoints.MapGet("/media/{id:guid}/film", (Guid id, MediaDbContext db, IMediaStorage storage, HttpContext http, CancellationToken cancellationToken) =>
            ServeAsync(id, Part.Film, db, storage, http, cancellationToken));
        endpoints.MapGet("/media/{id:guid}/state", async (Guid id, MediaDbContext db, CancellationToken cancellationToken) =>
            await db.Items.Where(i => i.Id == id).Select(i => new { state = i.State.ToString().ToLowerInvariant(), progress = i.Progress })
                .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) is { } state
                ? Results.Json(state)
                : Results.NotFound());
    }

    private enum Part
    {
        File,
        Thumbnail,
        Film,
    }

    private static async Task<IResult> ServeAsync(Guid id, Part part, MediaDbContext db, IMediaStorage storage, HttpContext http, CancellationToken cancellationToken)
    {
        var picture = part != Part.File;
        var item = await db.Items.Where(i => i.Id == id)
            .Select(i => new { i.OrganizationId, i.Name, i.Extension, i.ContentType, i.State })
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (item is null || (part != Part.Thumbnail && item.State != MediaState.Ready))
        {
            return Results.NotFound();
        }

        http.Response.Headers.XContentTypeOptions = "nosniff";
        var tag = new EntityTagHeaderValue($"\"{id:N}{part switch { Part.Thumbnail => "t", Part.Film => "f", _ => "" }}\"");
        var key = part switch
        {
            Part.Thumbnail => StorageKeys.Thumbnail(item.OrganizationId, id),
            Part.Film => StorageKeys.Film(item.OrganizationId, id),
            _ => StorageKeys.File(item.OrganizationId, id, item.Extension),
        };
        var file = storage.OpenRead(key);
        var download = !picture && http.Request.Query.ContainsKey("download") ? item.Name + item.Extension : null;

        // A ready media never changes under its id (a retouch makes a new one): the browser keeps it without asking again,
        // so the library and the viewer do not reload their pictures (medias.md, rule 13 bis). Before that, it asks each time.
        http.Response.Headers.CacheControl = item.State == MediaState.Ready && file is not null ? "private, max-age=2592000, immutable" : "private, no-cache";
        return file is null
            ? Results.NotFound()
            : Results.Stream(file, picture ? "image/jpeg" : item.ContentType, fileDownloadName: download, entityTag: tag, enableRangeProcessing: !picture);
    }
}
