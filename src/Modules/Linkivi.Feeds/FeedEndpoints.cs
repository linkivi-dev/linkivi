using Linkivi.Feeds.Contracts;
using Linkivi.Modularity;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Linkivi.Feeds;

/// <summary>
/// The image of an article for the back-office's preview (applications.md, rule 53): only to a member of an organization, and only for
/// a feed that organization read. The image is read through the protected outgoing calls, never by the browser on the feed's site.
/// </summary>
internal static class FeedEndpoints
{
    public const string ImagePath = "/feeds/image";

    public static void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet(ImagePath, async (string? address, string? image, ICurrentOrganization organization, IFeeds feeds, HttpContext http, CancellationToken cancellationToken) =>
        {
            if (organization.OrganizationId is null || string.IsNullOrEmpty(address) || string.IsNullOrEmpty(image)
                || await feeds.ImageAsync(address, image, cancellationToken).ConfigureAwait(false) is not { } found)
            {
                return Results.NotFound();
            }

            http.Response.Headers.CacheControl = "private, max-age=3600";
            http.Response.Headers.XContentTypeOptions = "nosniff";
            return Results.File(found.Content, found.ContentType);
        });
}
