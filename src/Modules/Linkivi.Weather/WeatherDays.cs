using Linkivi.Weather.Contracts;

namespace Linkivi.Weather;

/// <summary>
/// The days of a forecast at the company's time (applications.md, rule 70): lowest and highest temperatures of the hours of each day, and
/// the sky of the hour closest to 1 PM. A derived product of MET Norway's data, as its terms ask to say.
/// </summary>
internal static class WeatherDays
{
    public const int Count = 5;

    public static IReadOnlyList<WeatherDay> Of(IReadOnlyList<WeatherHour> hours, TimeZoneInfo zone, DateTimeOffset now)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        return hours
            .Select(h => (Hour: h, Local: TimeZoneInfo.ConvertTime(h.At, zone).DateTime))
            .GroupBy(h => DateOnly.FromDateTime(h.Local))
            .Where(g => g.Key >= today)
            .OrderBy(g => g.Key)
            .Take(Count)
            .Select(g => new WeatherDay(
                g.Key,
                Math.Round(g.Min(h => h.Hour.Temperature)),
                Math.Round(g.Max(h => h.Hour.Temperature)),
                g.OrderBy(h => Math.Abs((h.Local.TimeOfDay - TimeSpan.FromHours(13)).TotalMinutes)).First().Hour.Sky))
            .ToList();
    }
}
