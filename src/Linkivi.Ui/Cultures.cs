using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;

namespace Linkivi.Ui;

/// <summary>
/// Interface languages. The person's choice is kept in a cookie and on their account; without it,
/// the browser's language is used, and English when the browser asks for a language Linkivi does not have.
/// </summary>
public static class Cultures
{
    public const string Default = "en";

    public static IReadOnlyList<string> Supported { get; } = ["en", "fr"];

    public static bool IsSupported(string? culture) =>
        culture is not null && Supported.Contains(culture, StringComparer.OrdinalIgnoreCase);

    /// <summary>The language's own name, as its speakers write it: « English », « Français ».</summary>
    public static string NativeName(string culture)
    {
        var name = CultureInfo.GetCultureInfo(culture).NativeName;
        return char.ToUpper(name[0], CultureInfo.GetCultureInfo(culture)) + name[1..];
    }

    public static string Current => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

    /// <summary>Remembers the language in the browser for a year.</summary>
    public static void WriteCookie(HttpContext http, string culture)
    {
        ArgumentNullException.ThrowIfNull(http);
        http.Response.Cookies.Append(
            CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture.ToLowerInvariant())),
            new CookieOptions
            {
                MaxAge = TimeSpan.FromDays(365),
                IsEssential = true,
                HttpOnly = true,
                Secure = http.Request.IsHttps,
                SameSite = SameSiteMode.Lax,
            });
    }

    /// <summary>The language the browser cookie holds, if it is one Linkivi has.</summary>
    public static string? FromCookie(HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);
        var value = http.Request.Cookies[CookieRequestCultureProvider.DefaultCookieName];
        var culture = value is null ? null : CookieRequestCultureProvider.ParseCookieValue(value)?.UICultures.FirstOrDefault().Value;
        return IsSupported(culture) ? culture : null;
    }

    public static RequestLocalizationOptions RequestLocalizationOptions()
    {
        var cultures = Supported.Select(name => new CultureInfo(name)).ToList();
        return new RequestLocalizationOptions
        {
            DefaultRequestCulture = new(Default),
            SupportedCultures = cultures,
            SupportedUICultures = cultures,
        };
    }
}
