using Microsoft.AspNetCore.Http;

namespace Linkivi.Playlists.Pages;

/// <summary>
/// « À la une » (applications.md, rule 18): one application the company can install and has not, drawn at random each time the Store is opened,
/// never twice in a row when there is a choice; when nothing is left to install, one that is announced (« Bientôt »). A cookie of the browser session remembers the last one. The one drawn is carried by the links
/// of the Store (« kept »), until it is installed.
/// </summary>
internal static class StoreFeatured
{
    private const string Cookie = "linkivi.store-featured";

    public static string? Choose(HttpContext http, IReadOnlySet<string> notInstalled, IReadOnlySet<string> locked, string? kept)
    {
        var items = Catalogue.Applications.SelectMany(g => g.Items).ToList();
        var candidates = items.Where(i => i.Installed is { } app && notInstalled.Contains(app) && !locked.Contains(app)).Select(i => i.Key).ToList();
        if (candidates.Count == 0)
        {
            candidates = items.Where(i => i.Installed is null).Select(i => i.Key).ToList();
        }

        if (kept is not null && candidates.Contains(kept))
        {
            return kept;
        }

        if (Draw(candidates, http.Request.Cookies[Cookie]) is not { } drawn)
        {
            return null;
        }

        http.Response.Cookies.Append(Cookie, drawn, new CookieOptions { HttpOnly = true, IsEssential = true, SameSite = SameSiteMode.Lax, Secure = http.Request.IsHttps });
        return drawn;
    }

    public static string? Draw(IReadOnlyList<string> candidates, string? last)
    {
        var others = candidates.Count > 1 ? candidates.Where(c => c != last).ToList() : candidates;
        return others.Count == 0 ? null : others[Random.Shared.Next(others.Count)];
    }
}
