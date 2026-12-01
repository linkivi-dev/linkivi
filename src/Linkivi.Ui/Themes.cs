using Microsoft.AspNetCore.Http;

namespace Linkivi.Ui;

/// <summary>
/// Light or dark interface (charte « Thème »). « system » follows the device. The choice is kept on the account
/// and, for the pages shown before signing in, in a cookie.
/// </summary>
public static class Themes
{
    public const string System = "system";
    public const string Light = "light";
    public const string Dark = "dark";
    public const string CookieName = "linkivi-theme";

    public static IReadOnlyList<string> Supported { get; } = [System, Light, Dark];

    public static bool IsSupported(string? theme) =>
        theme is not null && Supported.Contains(theme, StringComparer.Ordinal);

    public static void WriteCookie(HttpContext http, string theme)
    {
        ArgumentNullException.ThrowIfNull(http);
        http.Response.Cookies.Append(CookieName, theme, new CookieOptions
        {
            MaxAge = TimeSpan.FromDays(365),
            IsEssential = true,
            HttpOnly = true,
            Secure = http.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
        });
    }

    public static string? FromCookie(HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);
        var value = http.Request.Cookies[CookieName];
        return IsSupported(value) ? value : null;
    }
}
