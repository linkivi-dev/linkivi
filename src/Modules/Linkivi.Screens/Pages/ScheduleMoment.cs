using System.Globalization;
using Microsoft.Extensions.Localization;

namespace Linkivi.Screens.Pages;

/// <summary>The moment of a scheduled publication, typed and shown in the company's time zone (spec ecrans.md, rules 21 and 23).</summary>
internal static class ScheduleMoment
{
    private const string DayPattern = "yyyy-MM-dd";
    private const string TimePattern = "HH:mm";

    /// <summary>The day and hour typed, in the company's time zone; null when one is missing, unreadable, or skipped by a clock change.</summary>
    public static DateTimeOffset? Parse(string? day, string? time, TimeZoneInfo zone)
    {
        if (!DateOnly.TryParseExact(day, DayPattern, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            || !TimeOnly.TryParseExact(time, TimePattern, CultureInfo.InvariantCulture, DateTimeStyles.None, out var hour))
        {
            return null;
        }

        var local = date.ToDateTime(hour, DateTimeKind.Unspecified);
        return zone.IsInvalidTime(local) ? null : new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }

    public static string Day(DateTimeOffset moment, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTime(moment, zone).ToString(DayPattern, CultureInfo.InvariantCulture);

    public static string Time(DateTimeOffset moment, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTime(moment, zone).ToString(TimePattern, CultureInfo.InvariantCulture);

    /// <summary>« mercredi 24 décembre à 08:00 ».</summary>
    public static string Long(DateTimeOffset moment, TimeZoneInfo zone, IStringLocalizer<ScreenText> t) =>
        TimeZoneInfo.ConvertTime(moment, zone).ToString(t["MomentFormat"], CultureInfo.CurrentCulture);

    /// <summary>« mer. 24 déc. 08:00 », on the card of a scheduled screen.</summary>
    public static string Short(DateTimeOffset moment, TimeZoneInfo zone, IStringLocalizer<ScreenText> t) =>
        TimeZoneInfo.ConvertTime(moment, zone).ToString(t["PillFormat"], CultureInfo.CurrentCulture);
}
