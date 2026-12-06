using System.Globalization;
using Linkivi.Feeds.Contracts;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Linkivi.Playlists.Compositions;

/// <summary>A feed asked by the composer: « Vérifier » reads it now, otherwise the articles the server keeps are enough.</summary>
public sealed record FeedAsked(string? Address, bool Check);

/// <summary>
/// The articles of a Flux RSS element for the composer (compositions.md, rule 11 ter): read by the server only, for an editor, while the
/// application is installed (applications.md, rule 17 bis). Pictures go through the protected address of the feeds module.
/// </summary>
internal static class CompositionFeeds
{
    public static void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/compositions/feed", async (
            FeedAsked asked, IFeeds feeds, ApplicationSettings applications, PlaylistAccess access, IAntiforgery antiforgery, HttpContext http,
            CancellationToken cancellationToken) =>
        {
            if (!access.CanEdit)
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            if (!await antiforgery.IsRequestValidAsync(http).ConfigureAwait(false))
            {
                return Results.BadRequest(new { reason = "token" });
            }

            if (!(await applications.EnabledAsync(cancellationToken).ConfigureAwait(false)).Contains(Applications.Rss))
            {
                return Results.NotFound();
            }

            if (FeedAddress.Normalize(asked.Address) is not { } address)
            {
                return Answer("invalid", null, "");
            }

            if (!asked.Check && await feeds.LatestAsync(address, cancellationToken).ConfigureAwait(false) is { } kept)
            {
                return Answer("found", kept, address);
            }

            var check = await feeds.CheckAsync(address, cancellationToken).ConfigureAwait(false);
            return check.Status switch
            {
                FeedStatus.Found => Answer("found", check.News, address),
                FeedStatus.Invalid => Answer("invalid", null, address),
                FeedStatus.NotAFeed => Answer("notAFeed", null, address),
                _ => Answer("unreachable", null, address),
            };
        }).ExcludeFromDescription();

    private static IResult Answer(string status, FeedNews? news, string address)
    {
        var escaped = Uri.EscapeDataString(address);
        return Results.Json(new
        {
            status,
            title = news?.Title ?? "",
            articles = (news?.Articles ?? []).Select(a => new
            {
                title = a.Title,
                summary = a.Summary,
                date = a.PublishedAt?.ToString("O", CultureInfo.InvariantCulture),
                link = a.Link,
                image = a.Image is { } image ? $"/feeds/image?address={escaped}&image={Uri.EscapeDataString(image)}" : null,
            }),
        });
    }
}
