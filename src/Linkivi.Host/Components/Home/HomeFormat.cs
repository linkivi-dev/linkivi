using System.Globalization;
using Microsoft.Extensions.Localization;

namespace Linkivi.Host.Components.Home;

/// <summary>How the home page writes durations, moments, sizes and the end of a content (spec accueil.md).</summary>
public static class HomeFormat
{
    /// <summary>« 45 s », « 12 min », « 2 h 14 », « 3 j »: how long a screen has been silent (rule 8).</summary>
    public static string Since(TimeSpan length, IStringLocalizer<HomeText> t)
    {
        length = length < TimeSpan.Zero ? TimeSpan.Zero : length;
        return length.TotalMinutes < 1 ? t["DurSeconds", (int)length.TotalSeconds]
            : length.TotalHours < 1 ? t["DurMinutes", (int)length.TotalMinutes]
            : length.TotalDays < 1 ? t["DurHours", (int)length.TotalHours, length.Minutes.ToString("00", CultureInfo.InvariantCulture)]
            : t["DurDays", (int)length.TotalDays];
    }

    /// <summary>« aujourd'hui à 13:02 », « hier à 17:40 », « le 28/11/2026 à 09:05 », in the company's time zone.</summary>
    public static string At(DateTimeOffset moment, DateTimeOffset now, TimeZoneInfo zone, IStringLocalizer<HomeText> t)
    {
        var local = TimeZoneInfo.ConvertTime(moment, zone).DateTime;
        var today = TimeZoneInfo.ConvertTime(now, zone).Date;
        var time = local.ToString("t", CultureInfo.CurrentCulture);
        return local.Date == today ? t["TodayAt", time]
            : local.Date == today.AddDays(-1) ? t["YesterdayAt", time]
            : t["OnDateAt", local.ToString("d", CultureInfo.CurrentCulture), time];
    }

    /// <summary>« mercredi 24 décembre à 08:00 » (long) or « 24 déc. à 08:00 »: the moment of a scheduled publication.</summary>
    public static string Moment(DateTimeOffset moment, TimeZoneInfo zone, IStringLocalizer<HomeText> t, bool brief = false) =>
        TimeZoneInfo.ConvertTime(moment, zone).ToString(t[brief ? "MomentBrief" : "MomentLong"], CultureInfo.CurrentCulture);

    /// <summary>« à l'instant », « il y a 12 min », « il y a 3 h », then « hier à 17:40 », « lundi à 09:05 », « le 21/11/2026 à 09:05 » (rule 13).</summary>
    public static string Ago(DateTimeOffset moment, DateTimeOffset now, TimeZoneInfo zone, IStringLocalizer<HomeText> t)
    {
        var ago = now - moment;
        var local = TimeZoneInfo.ConvertTime(moment, zone).DateTime;
        var today = TimeZoneInfo.ConvertTime(now, zone).Date;
        var time = local.ToString("t", CultureInfo.CurrentCulture);
        return ago.TotalMinutes < 1 ? t["JustNow"]
            : ago.TotalHours < 1 ? t["MinutesAgo", (int)ago.TotalMinutes]
            : local.Date == today ? t["HoursAgo", (int)ago.TotalHours]
            : local.Date == today.AddDays(-1) ? t["YesterdayAt", time]
            : local.Date > today.AddDays(-7) ? t["WeekdayAt", local.ToString("dddd", CultureInfo.CurrentCulture), time]
            : t["OnDateAt", local.ToString("d", CultureInfo.CurrentCulture), time];
    }

    /// <summary>« s'arrête ce soir », « s'arrête dans 3 jours », « s'est arrêté hier »… for a content whose last day is <paramref name="to"/>.</summary>
    public static string Ending(DateOnly to, DateOnly today, IStringLocalizer<HomeText> t) => (to.DayNumber - today.DayNumber) switch
    {
        0 => t["EndsToday"],
        1 => t["EndsTomorrow"],
        > 1 and var days => t["EndsIn", days],
        -1 => t["EndedYesterday"],
        var days => t["EndedAgo", -days],
    };

    /// <summary>« 412 Ko », « 2,4 Mo », « 1,2 Go » (« KB », « MB », « GB » in English).</summary>
    public static string Size(long bytes, IStringLocalizer<HomeText> t)
    {
        const double Kilo = 1024;
        if (bytes < Kilo * Kilo)
        {
            return t["SizeKb", (long)Math.Round(bytes / Kilo)];
        }

        var megabytes = bytes / (Kilo * Kilo);
        return megabytes >= Kilo
            ? t["SizeGb", (megabytes / Kilo).ToString("0.#", CultureInfo.CurrentCulture)]
            : t["SizeMb", megabytes.ToString(megabytes < 10 ? "0.#" : "0", CultureInfo.CurrentCulture)];
    }

    /// <summary>« Accueil 1, Accueil 2, Totem entrée » and « … » after three names.</summary>
    public static string Names(IEnumerable<string> names)
    {
        var list = names.ToList();
        return string.Join(", ", list.Take(3)) + (list.Count > 3 ? ", …" : "");
    }
}
