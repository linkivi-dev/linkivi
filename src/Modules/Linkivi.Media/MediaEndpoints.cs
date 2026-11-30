using Linkivi.Media.Storage;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;

namespace Linkivi.Media;

/// <summary>
/// The files of the media, to the members of their organization only (spec medias.md, rule 7).
/// The browser keeps them but asks again each time, so that a removed member reads nothing more (ADR 0009).
/// </summary>
internal static class MediaEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/media/{id:guid}", (Guid id, MediaDbContext db, IMediaStorage storage, HttpContext http, CancellationToken cancellationToken) =>
            ServeAsync(id, thumbnail: false, db, storage, http, cancellationToken));
        endpoints.MapGet("/media/{id:guid}/thumbnail", (Guid id, MediaDbContext db, IMediaStorage storage, HttpContext http, CancellationToken cancellationToken) =>
            ServeAsync(id, thumbnail: true, db, storage, http, cancellationToken));
    }

    private static async Task<IResult> ServeAsync(Guid id, bool thumbnail, MediaDbContext db, IMediaStorage storage, HttpContext http, CancellationToken cancellationToken)
    {
        var item = await db.Items.Where(i => i.Id == id)
            .Select(i => new { i.OrganizationId, i.Extension, i.ContentType })
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (item is null)
        {
            return Results.NotFound();
        }

        http.Response.Headers.CacheControl = "private, no-cache";
        http.Response.Headers.XContentTypeOptions = "nosniff";
        var tag = new EntityTagHeaderValue($"\"{id:N}{(thumbnail ? "t" : "")}\"");
        var key = thumbnail ? StorageKeys.Thumbnail(item.OrganizationId, id) : StorageKeys.File(item.OrganizationId, id, item.Extension);
        var file = storage.OpenRead(key);
        return file is null
            ? Results.NotFound()
            : Results.Stream(file, thumbnail ? "image/jpeg" : item.ContentType, entityTag: tag);
    }
}
