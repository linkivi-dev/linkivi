using Linkivi.Screens.Remote;
using Linkivi.Screens.Updates;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace Linkivi.Screens.Player;

/// <summary>
/// What a device answers to the orders of a person (players.md, rules 43 to 49; ADR 0051 and 0052), with its token. Not limited per address: many
/// screens of a zone answer at once from the same one.
/// </summary>
internal static class PlayerRemoteEndpoints
{
    public static void Map(RouteGroupBuilder api)
    {
        api.MapPost("/commands/{id:guid}/receipt", async Task<Results<NoContent, NotFound, UnauthorizedHttpResult>> (Guid id, PlayerSession session, ScreenCommands commands, RefreshProgress progress, HttpContext http, CancellationToken cancellationToken) =>
            {
                if (await session.ScreenAsync(http, cancellationToken) is not { } screen)
                {
                    return TypedResults.Unauthorized();
                }

                if (!await commands.ReceiveAsync(screen.Id, id, cancellationToken))
                {
                    return TypedResults.NotFound();
                }

                // The pages follow it from now on, not from the first file.
                if (await commands.IsRefreshAsync(screen.Id, id, cancellationToken))
                {
                    progress.Say(id, 0);
                }

                return TypedResults.NoContent();
            })
            .DisableRateLimiting()
            .WithSummary("The device received the order and is about to carry it out. Not found: too late or already received, it must do nothing.");
        api.MapPost("/commands/{id:guid}/progress", async Task<Results<NoContent, UnauthorizedHttpResult>> (Guid id, PlayerRefresh refresh, PlayerSession session, ScreenCommands commands, RefreshProgress progress, HttpContext http, CancellationToken cancellationToken) =>
            {
                if (await session.ScreenAsync(http, cancellationToken) is not { } screen)
                {
                    return TypedResults.Unauthorized();
                }

                if (await commands.IsRefreshAsync(screen.Id, id, cancellationToken))
                {
                    progress.Say(id, refresh.Percent);
                }

                return TypedResults.NoContent();
            })
            .DisableRateLimiting()
            .WithSummary("How far the device is in taking all its files again, 100 once over.");
        api.MapPost("/updates/{id:guid}", async Task<Results<NoContent, NotFound, UnauthorizedHttpResult>> (Guid id, PlayerUpdateNews news, PlayerSession session, UpdateQueue updates, HttpContext http, CancellationToken cancellationToken) =>
            {
                if (await session.ScreenAsync(http, cancellationToken) is not { } screen)
                {
                    return TypedResults.Unauthorized();
                }

                return await updates.TellAsync(screen.Id, id, news, cancellationToken) ? TypedResults.NoContent() : TypedResults.NotFound();
            })
            .DisableRateLimiting()
            .WithSummary("Where the update asked by 'update' stands. Not found: it is over for the server.");
        api.MapPost("/captures/{id:guid}", async Task<Results<NoContent, NotFound, BadRequest, UnauthorizedHttpResult>> (Guid id, PlayerSession session, ScreenShots shots, HttpContext http, CancellationToken cancellationToken) =>
            {
                if (await session.ScreenAsync(http, cancellationToken) is not { } screen)
                {
                    return TypedResults.Unauthorized();
                }

                if (!shots.IsAsked(screen.Id, id))
                {
                    return TypedResults.NotFound();
                }

                if (await ReadAsync(http.Request, cancellationToken) is not { } image)
                {
                    return TypedResults.BadRequest();
                }

                return shots.Answer(screen.Id, id, new Shot(ShotOutcome.Taken, image)) ? TypedResults.NoContent() : TypedResults.NotFound();
            })
            .Accepts<byte[]>("image/jpeg")
            .DisableRateLimiting()
            .WithSummary("The image of what the device shows, asked by 'capture': a JPEG of 1 MB at most, given to who asked and not stored.");
        api.MapPost("/captures/{id:guid}/failure", async Task<Results<NoContent, UnauthorizedHttpResult>> (Guid id, PlayerNoCapture failure, PlayerSession session, ScreenShots shots, HttpContext http, CancellationToken cancellationToken) =>
            {
                if (await session.ScreenAsync(http, cancellationToken) is not { } screen)
                {
                    return TypedResults.Unauthorized();
                }

                shots.Answer(screen.Id, id, Shot.Without(failure.Reason == "unsupported" ? ShotOutcome.Unsupported : ShotOutcome.Failed));
                return TypedResults.NoContent();
            })
            .DisableRateLimiting()
            .WithSummary("The device cannot give its image: « unsupported » or « failed ».");
    }

    /// <summary>The body, or null when it is not a JPEG or is too big.</summary>
    private static async Task<byte[]?> ReadAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        if (request.ContentLength > ScreenShots.MaxBytes)
        {
            return null;
        }

        using var image = new MemoryStream();
        var buffer = new byte[64 * 1024];
        while (await request.Body.ReadAsync(buffer, cancellationToken).ConfigureAwait(false) is > 0 and var count)
        {
            if (image.Length + count > ScreenShots.MaxBytes)
            {
                return null;
            }

            image.Write(buffer, 0, count);
        }

        return ScreenShots.IsJpeg(image.GetBuffer().AsSpan(0, (int)image.Length)) ? image.ToArray() : null;
    }
}
