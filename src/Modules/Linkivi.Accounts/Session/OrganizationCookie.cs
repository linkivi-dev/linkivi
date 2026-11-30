using Microsoft.AspNetCore.Http;

namespace Linkivi.Accounts.Session;

/// <summary>
/// The organization chosen in this browser. It is only a choice: membership is checked again on
/// every request.
/// </summary>
internal static class OrganizationCookie
{
    private const string Name = "linkivi.organization";

    public static Guid? Read(HttpContext http) =>
        Guid.TryParse(http.Request.Cookies[Name], out var id) ? id : null;

    public static void Write(HttpContext http, Guid organizationId) =>
        http.Response.Cookies.Append(Name, organizationId.ToString(), new CookieOptions
        {
            MaxAge = TimeSpan.FromDays(14),
            IsEssential = true,
            HttpOnly = true,
            Secure = http.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
        });

    public static void Delete(HttpContext http) => http.Response.Cookies.Delete(Name);
}
