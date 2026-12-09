using System.Globalization;
using Microsoft.Extensions.Localization;

namespace Linkivi.Screens.Pages;

/// <summary>How the pages write the device and its last contact (decision 5).</summary>
internal static class ScreenFormat
{
    public static string Device(DeviceView device, IStringLocalizer<ScreenText> t) =>
        device.LastSeenAt is null ? t["NeverConnected"]
        : t["DevicePlayer", device.PlayerType switch
        {
            "web" => t["DeviceWeb"].Value,
            "androidtv" => t["Device_androidtv"].Value,
            "raspberry" => t["Device_raspberry"].Value,
            _ => device.PlayerType ?? "",
        }, device.PlayerVersion ?? ""];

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

    /// <summary>« il y a 12 s · Player web 1.0 », or « Jamais connecté » (decision 3).</summary>
    public static string Line(DeviceView device, DateTimeOffset now, TimeZoneInfo zone, IStringLocalizer<ScreenText> t) =>
        device.LastSeenAt is null ? Device(device, t) : $"{Contact(device.LastSeenAt, now, zone, t)} · {Device(device, t)}";

    /// <summary>« 3 écrans · 2 en ligne · 1 hors ligne ».</summary>
    public static string Summary(IReadOnlyCollection<ScreenState> states, IStringLocalizer<ScreenText> t)
    {
        var parts = new List<string> { states.Count == 1 ? t["ScreensOne"] : t["ScreensMany", states.Count] };
        foreach (var (state, key) in new[] { (ScreenState.Online, "OnlineCount"), (ScreenState.Updating, "UpdatingCount"), (ScreenState.Asleep, "AsleepCount"), (ScreenState.Offline, "OfflineCount") })
        {
            if (states.Count(s => s == state) is > 0 and var count)
            {
                parts.Add(t[key, count]);
            }
        }

        return string.Join(" · ", parts);
    }

    public static TimeZoneInfo Zone(string? timeZone) =>
        timeZone is not null && TimeZoneInfo.TryFindSystemTimeZoneById(timeZone, out var zone) ? zone : TimeZoneInfo.Utc;

    public static string Class(ScreenState state) => state switch
    {
        ScreenState.Online => "tag tag-ok",
        ScreenState.Updating => "tag tag-sync",
        ScreenState.Asleep => "tag tag-sleep",
        _ => "tag tag-off",
    };

    public static string Label(ScreenState state, IStringLocalizer<ScreenText> t) => state switch
    {
        ScreenState.Online => t["StateOnline"],
        ScreenState.Updating => t["StateUpdating"],
        ScreenState.Asleep => t["StateAsleep"],
        _ => t["StateOffline"],
    };
}
