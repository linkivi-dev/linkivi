using Linkivi.Media.Contracts;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace Linkivi.Media;

/// <summary>How far the copies into the library are, read again by copies.js, and what the person does with them (medias.md, rule 26).</summary>
internal static class LibraryCopyEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(ILibraryCopies.Path, async (ILibraryCopies copies, HttpContext http, CancellationToken cancellationToken) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return Results.Json((await copies.FollowedAsync(cancellationToken).ConfigureAwait(false))
                .Select(c => new { id = c.Id, step = c.Step.ToString(), label = c.Label, percent = c.Percent }));
        });

        // « Voir »: the media, or the images of a file with several pages; the copy leaves the panel.
        endpoints.MapGet(ILibraryCopies.Path + "/{id:guid}/open", async (Guid id, MediaAccess access, ILibraryCopies copies, CancellationToken cancellationToken) =>
        {
            if (!access.CanView)
            {
                return Results.LocalRedirect("/media");
            }

            var copy = (await copies.FollowedAsync(cancellationToken).ConfigureAwait(false)).FirstOrDefault(c => c.Id == id);
            await copies.CloseAsync(id, cancellationToken).ConfigureAwait(false);
            return Results.LocalRedirect(copy is null ? "/media" : LibraryCopyLinks.See(copy));
        });
        endpoints.MapPost(ILibraryCopies.Path + "/{id:guid}/cancel", (Guid id, ILibraryCopies copies, MediaAccess access, IAntiforgery antiforgery, HttpContext http, CancellationToken cancellationToken) =>
            ActAsync(access.CanEdit, () => copies.CancelAsync(id, cancellationToken), antiforgery, http)).DisableAntiforgery();
        endpoints.MapPost(ILibraryCopies.Path + "/close", (ILibraryCopies copies, MediaAccess access, IAntiforgery antiforgery, HttpContext http, CancellationToken cancellationToken) =>
            ActAsync(access.CanView, () => copies.CloseAsync(null, cancellationToken), antiforgery, http)).DisableAntiforgery();
    }

    /// <summary>The token is checked here, as for « /logout »; then back to the page the person was on.</summary>
    private static async Task<IResult> ActAsync(bool allowed, Func<Task> act, IAntiforgery antiforgery, HttpContext http)
    {
        if (!await antiforgery.IsRequestValidAsync(http).ConfigureAwait(false))
        {
            return Results.BadRequest();
        }

        if (!allowed)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        await act().ConfigureAwait(false);
        var back = http.Request.HasFormContentType ? http.Request.Form["returnUrl"].ToString() : null;
        return Results.LocalRedirect(RedirectHttpResult.IsLocalUrl(back) ? back! : "/media");
    }
}
