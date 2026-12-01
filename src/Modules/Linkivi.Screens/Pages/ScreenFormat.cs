using System.Globalization;
using Microsoft.Extensions.Localization;

namespace Linkivi.Screens.Pages;

/// <summary>How the pages write the device and its last contact (decision 5).</summary>
internal static class ScreenFormat
{
    public static string Device(DeviceView device, IStringLocalizer<ScreenText> t) =>
        device.LastSeenAt is null ? t["NeverConnected"]
        : t["DevicePlayer", device.PlayerType == "web" ? t["DeviceWeb"].Value : device.PlayerType ?? "", device.PlayerVersion ?? ""];

    public static string Contact(DateTimeOffset? lastSeen, DateTimeOffset now, TimeZoneInfo zone, IStringLocalizer<ScreenText> t)
    {
        if (lastSeen is not { } seen)
        {
            return "—";
        }

        var ago = now - seen < TimeSpan.Zero ? TimeSpan.Zero : now - seen;
        return ago.TotalSeconds < 60 ? t["AgoSeconds", (int)ago.TotalSeconds]
            : ago.TotalMinutes < 60 ? t["AgoMinutes", (int)ago.TotalMinutes]
            : ago.TotalHours < 24 ? t["AgoHours", (int)ago.TotalHours]
            : t["OnDate", TimeZoneInfo.ConvertTime(seen, zone).ToString("d", CultureInfo.CurrentCulture)];
    }

    public static TimeZoneInfo Zone(string? timeZone) =>
        timeZone is not null && TimeZoneInfo.TryFindSystemTimeZoneById(timeZone, out var zone) ? zone : TimeZoneInfo.Utc;

    public static string Class(ScreenState state) => state switch
    {
        ScreenState.Online => "tag tag-ok",
        ScreenState.Updating => "tag tag-sync",
        _ => "tag tag-off",
    };

    public static string Label(ScreenState state, IStringLocalizer<ScreenText> t) => state switch
    {
        ScreenState.Online => t["StateOnline"],
        ScreenState.Updating => t["StateUpdating"],
        _ => t["StateOffline"],
    };
}
