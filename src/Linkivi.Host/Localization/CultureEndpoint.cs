using Microsoft.AspNetCore.Localization;

namespace Linkivi.Host.Localization;

internal static class CultureEndpoint
{
    public const string Path = "/culture";

    /// <summary>
    /// <c>GET /culture/{culture}?returnUrl=/somewhere</c> stores the chosen language and goes back
    /// to the page. Only local return addresses are followed.
    /// </summary>
    public static IEndpointRouteBuilder MapCultureEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(Path + "/{culture}", (string culture, string? returnUrl, HttpContext http) =>
        {
            if (!Cultures.IsSupported(culture))
            {
                return Results.NotFound();
            }

            http.Response.Cookies.Append(
                CookieRequestCultureProvider.DefaultCookieName,
                CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture.ToLowerInvariant())),
                new CookieOptions { MaxAge = TimeSpan.FromDays(365), IsEssential = true, HttpOnly = true, SameSite = SameSiteMode.Lax });

            var target = !string.IsNullOrEmpty(returnUrl) && IsLocal(returnUrl) ? returnUrl : "/";
            return Results.LocalRedirect(target);
        });
        return endpoints;
    }

    private static bool IsLocal(string url) =>
        url.StartsWith('/') && !url.StartsWith("//", StringComparison.Ordinal) && !url.StartsWith("/\\", StringComparison.Ordinal);
}
