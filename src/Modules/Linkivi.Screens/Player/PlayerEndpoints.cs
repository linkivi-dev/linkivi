using Linkivi.Accounts.Contracts;
using Linkivi.Screens.Remote;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Linkivi.Screens.Player;

/// <summary>
/// The contract between the server and the players, version 1 (ADR 0010, contracts/player-v1.json).
/// The device proves who it is with its token alone; nobody is signed in.
/// </summary>
internal static class PlayerEndpoints
{
    public const string Prefix = "/api/player/v1";

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup(Prefix).AllowAnonymous().WithMetadata(WithoutSignedInPerson.Instance).WithTags("Player");
        api.MapPost("/pairing", async (PairingDevice? device, PairingService pairing, CancellationToken cancellationToken) =>
            TypedResults.Ok(await pairing.CreateAsync(device, cancellationToken)))
            .WithSummary("Asks for a pairing code, saying what the device is if it wants. Limited per address.");
        api.MapGet("/pairing", async Task<Results<Ok<PairingStatus>, NotFound>> (PairingService pairing, HttpContext http, CancellationToken cancellationToken) =>
            PlayerSession.SecretOf(http) is { } secret && await pairing.StatusAsync(secret, cancellationToken) is { } status
                ? TypedResults.Ok(status)
                : TypedResults.NotFound())
            .WithSummary("Whether the code was typed, with the secret as bearer token. Not found: ask for a new code.");
        api.MapGet("/state", async Task<Results<Ok<PlayerState>, UnauthorizedHttpResult>> (PlayerSession session, PlayerService player, ScreenCommands commands, HttpContext http, CancellationToken cancellationToken) =>
            {
                if (await session.ScreenAsync(http, cancellationToken) is not { } screen)
                {
                    return TypedResults.Unauthorized();
                }

                if (await commands.StateReadAsync(screen.Id, cancellationToken) && await session.ScreenAsync(http, cancellationToken) is { } changed)
                {
                    screen = changed;
                }

                return TypedResults.Ok(await player.StateAsync(screen, cancellationToken));
            })
            .WithSummary("What the screen shows, with the token. Unauthorized: the screen was deleted, forget the token.");
        api.MapPost("/heartbeat", async Task<Results<NoContent, UnauthorizedHttpResult>> (PlayerHeartbeat heartbeat, PlayerSession session, PlayerService player, HttpContext http, CancellationToken cancellationToken) =>
            {
                if (await session.ScreenAsync(http, cancellationToken) is not { } screen)
                {
                    return TypedResults.Unauthorized();
                }

                await player.HeartbeatAsync(screen, heartbeat, cancellationToken);
                return TypedResults.NoContent();
            })
            .DisableRateLimiting()
            .WithSummary("Sign of life, and confirmation of the revision shown.");
        api.MapGet("/media/{id:guid}", async Task<Results<FileStreamHttpResult, NotFound, UnauthorizedHttpResult>> (Guid id, PlayerSession session, PlayerService player, HttpContext http, CancellationToken cancellationToken) =>
            {
                if (await session.ScreenAsync(http, cancellationToken) is not { } screen)
                {
                    return TypedResults.Unauthorized();
                }

                if (await player.MediaAsync(screen, id, cancellationToken) is not { } file)
                {
                    return TypedResults.NotFound();
                }

                http.Response.Headers.CacheControl = "private, no-cache";
                http.Response.Headers.XContentTypeOptions = "nosniff";
                return TypedResults.Stream(file.Content, file.ContentType, entityTag: new EntityTagHeaderValue($"\"{id:N}\""));
            })
            .Produces<Stream>(StatusCodes.Status200OK, "image/jpeg", "image/png", "image/webp")
            .WithSummary("An image of the playlist the screen shows, with the token.");
        api.MapGet("/media/{id:guid}/link", async Task<Results<Ok<PlayerMediaLink>, NotFound, UnauthorizedHttpResult>> (Guid id, PlayerSession session, PlayerService player, HttpContext http, CancellationToken cancellationToken) =>
            {
                if (await session.ScreenAsync(http, cancellationToken) is not { } screen)
                {
                    return TypedResults.Unauthorized();
                }

                http.Response.Headers.CacheControl = "no-store";
                return await player.MediaLinkAsync(screen, id, cancellationToken) is { } link ? TypedResults.Ok(link) : TypedResults.NotFound();
            })
            .WithSummary("Where to download a media the screen shows: a signed address of the object store, or null for « /media/{id} ».");
        api.MapGet("/pages/{id:guid}", async Task<Results<FileStreamHttpResult, NotFound, UnauthorizedHttpResult>> (Guid id, PlayerSession session, PlayerService player, HttpContext http, CancellationToken cancellationToken) =>
            {
                if (await session.ScreenAsync(http, cancellationToken) is not { } screen)
                {
                    return TypedResults.Unauthorized();
                }

                if (await player.PageAsync(screen, id, cancellationToken) is not { } package)
                {
                    return TypedResults.NotFound();
                }

                http.Response.Headers.CacheControl = "private, no-cache";
                http.Response.Headers.XContentTypeOptions = "nosniff";
                return TypedResults.Stream(package, "application/json", entityTag: new EntityTagHeaderValue($"\"{id:N}\""));
            })
            .Produces<PlayerHtmlPackage>()
            .WithSummary("The package of a page the screen shows, with the token. It never changes: keep it to play without network.");
        api.MapGet("/feeds/{key}", async Task<Results<Ok<PlayerNews>, NotFound, UnauthorizedHttpResult>> (string key, PlayerSession session, PlayerService player, HttpContext http, CancellationToken cancellationToken) =>
            {
                if (await session.ScreenAsync(http, cancellationToken) is not { } screen)
                {
                    return TypedResults.Unauthorized();
                }

                http.Response.Headers.CacheControl = "no-store";
                return await player.NewsAsync(screen, key, cancellationToken) is { } news ? TypedResults.Ok(news) : TypedResults.NotFound();
            })
            .WithSummary("The latest articles of a feed the screen shows, with the token; ask again every 15 minutes. Not found: the feed never gave anything.");
        api.MapGet("/feeds/{key}/images/{image}", async Task<Results<FileContentHttpResult, NotFound, UnauthorizedHttpResult>> (string key, string image, PlayerSession session, PlayerService player, HttpContext http, CancellationToken cancellationToken) =>
            {
                if (await session.ScreenAsync(http, cancellationToken) is not { } screen)
                {
                    return TypedResults.Unauthorized();
                }

                if (await player.FeedImageAsync(screen, key, image, cancellationToken) is not { } file)
                {
                    return TypedResults.NotFound();
                }

                http.Response.Headers.CacheControl = "private, max-age=86400";
                http.Response.Headers.XContentTypeOptions = "nosniff";
                return TypedResults.File(file.Content, file.ContentType);
            })
            .Produces<byte[]>(StatusCodes.Status200OK, "image/jpeg", "image/png", "image/webp", "image/gif")
            .WithSummary("The image of an article of a feed the screen shows, with the token, read by the server (the screen never reaches the feed's site).");
        api.MapGet("/weather/{key}", async Task<Results<Ok<PlayerWeather>, NotFound, UnauthorizedHttpResult>> (string key, PlayerSession session, PlayerWeatherService weather, HttpContext http, CancellationToken cancellationToken) =>
            {
                if (await session.ScreenAsync(http, cancellationToken) is not { } screen)
                {
                    return TypedResults.Unauthorized();
                }

                http.Response.Headers.CacheControl = "no-store";
                return await weather.ForecastAsync(screen, key, cancellationToken) is { } forecast ? TypedResults.Ok(forecast) : TypedResults.NotFound();
            })
            .WithSummary("The forecast of a place a weather widget of the screen shows, with the token; ask again every 30 minutes and keep it. Not found: no forecast yet.");
        api.MapGet("/tables/{key}", async Task<Results<Ok<PlayerTable>, NotFound, UnauthorizedHttpResult>> (string key, PlayerSession session, PlayerTableService tables, HttpContext http, CancellationToken cancellationToken) =>
            {
                if (await session.ScreenAsync(http, cancellationToken) is not { } screen)
                {
                    return TypedResults.Unauthorized();
                }

                http.Response.Headers.CacheControl = "no-store";
                return await tables.ReadAsync(screen, key, cancellationToken) is { } table ? TypedResults.Ok(table) : TypedResults.NotFound();
            })
            .WithSummary("The values of a table the screen shows, with the token; ask again every 2 minutes at most (the server reads the sheet every 10 minutes) and keep them. Not found: never read yet.");
        api.MapGet("/events", async Task<Results<EmptyHttpResult, UnauthorizedHttpResult>> (PlayerSession session, PlayerService player, ScreenCommands commands, ScreenSignals signals, IOptions<PlayerOptions> options, HttpContext http, CancellationToken cancellationToken) =>
            {
                if (await session.ScreenAsync(http, cancellationToken) is not { } screen)
                {
                    return TypedResults.Unauthorized();
                }

                await PlayerEvents.StreamAsync(http, screen, player, commands, signals, TimeSpan.FromSeconds(options.Value.KeepAliveSeconds), cancellationToken);
                return TypedResults.Empty;
            })
            .Produces<string>(StatusCodes.Status200OK, "text/event-stream")
            .WithSummary("Server-sent events: 'revision' with the revision to show, now and at each change; 'command' with an order to carry out, { id, action }, action « restart », « refresh » or « capture ». Ends when the screen is deleted.");
        PlayerRemoteEndpoints.Map(api);
    }
}
