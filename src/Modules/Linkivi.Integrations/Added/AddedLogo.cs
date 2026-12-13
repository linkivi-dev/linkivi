using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Linkivi.Integrations.Added;

/// <summary>
/// The logo of an added provider, shown on the sign-in page to anyone (administration.md, rule 17). Served as an image that may run nothing
/// and fetch nothing, whatever it contains; without a logo, the generic one.
/// </summary>
internal static class AddedLogo
{
    private static readonly byte[] Generic = System.Text.Encoding.UTF8.GetBytes(
        $"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24">{Linkivi.Ui.ProviderLogo.GenericBody}</svg>""");

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/integrations/logo/{key}", async (string key, HttpContext http, AddedDirectory added, CancellationToken cancellationToken) =>
        {
            var logo = await added.LogoAsync(key, cancellationToken).ConfigureAwait(false) ?? (LogoFile.Svg, Generic);

            http.Response.Headers.ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'; sandbox";
            http.Response.Headers.XContentTypeOptions = "nosniff";
            http.Response.Headers.CacheControl = "no-cache";
            return Results.File(logo.Bytes, logo.Type);
        }).AllowAnonymous();
    }
}
