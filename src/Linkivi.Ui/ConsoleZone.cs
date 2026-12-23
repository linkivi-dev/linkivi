using Microsoft.AspNetCore.Http;

namespace Linkivi.Ui;

/// <summary>Where the reader of the console is: health.js writes the time zone of the browser in a cookie.</summary>
public static class ConsoleZone
{
    private const string Cookie = "linkivi-zone";

    /// <summary>Null when the browser has not said it yet.</summary>
    public static TimeZoneInfo? Of(HttpContext? http) =>
        http?.Request.Cookies[Cookie] is { } zone && TimeZoneInfo.TryFindSystemTimeZoneById(Uri.UnescapeDataString(zone), out var here) ? here : null;
}
