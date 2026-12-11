using System.Globalization;

namespace Linkivi.Weather.Contracts;

/// <summary>
/// A place the weather is shown for (applications.md, rule 65): its <paramref name="Name"/> (« Lausanne »), where it is
/// (<paramref name="Region"/>, « Vaud, Suisse ») and its point, kept to 4 decimals at most (MET Norway's terms).
/// </summary>
public sealed record WeatherPlace(string Name, string Region, double Latitude, double Longitude)
{
    public const int NameMaxLength = 80;

    /// <summary>True when the place has a name and its point is on Earth.</summary>
    public bool IsUsable => Name.Trim().Length is > 0 and <= NameMaxLength && Latitude is >= -90 and <= 90 && Longitude is >= -180 and <= 180
        && !double.IsNaN(Latitude) && !double.IsNaN(Longitude);

    /// <summary>The key of the place's forecast: its point to 2 decimals (about 1 km), shared by the places that close.</summary>
    public string Key => WeatherPoint.KeyOf(Latitude, Longitude);
}

/// <summary>The point a forecast is read for.</summary>
public static class WeatherPoint
{
    /// <summary>The forecasts are read and kept for points to 2 decimals (about 1 km).</summary>
    public static double Round(double degrees) => Math.Round(degrees, 2, MidpointRounding.AwayFromZero);

    /// <summary>« 46.52_6.63 »: names a forecast without anything else.</summary>
    public static string KeyOf(double latitude, double longitude) =>
        string.Create(CultureInfo.InvariantCulture, $"{Round(latitude):0.00}_{Round(longitude):0.00}");

    /// <summary>The point a key names; null for anything else.</summary>
    public static (double Latitude, double Longitude)? Parse(string? key)
    {
        var parts = key?.Split('_');
        return parts is [var lat, var lon]
            && double.TryParse(lat, NumberStyles.Float, CultureInfo.InvariantCulture, out var latitude)
            && double.TryParse(lon, NumberStyles.Float, CultureInfo.InvariantCulture, out var longitude)
            && latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180
            && KeyOf(latitude, longitude) == key
            ? (latitude, longitude)
            : null;
    }
}

/// <summary>
/// The sky in a few words, the same for every source (applications.md, rule 67): « clear », « partly », « cloudy », « fog », « rain »,
/// « sleet », « snow », « storm ».
/// </summary>
public static class Sky
{
    public const string Clear = "clear";
    public const string Partly = "partly";
    public const string Cloudy = "cloudy";
    public const string Fog = "fog";
    public const string Rain = "rain";
    public const string Sleet = "sleet";
    public const string Snow = "snow";
    public const string Storm = "storm";

    public static readonly IReadOnlyList<string> All = [Clear, Partly, Cloudy, Fog, Rain, Sleet, Snow, Storm];
}

public enum PlaceSearchStatus
{
    Found,

    /// <summary>The name is empty or too long.</summary>
    Invalid,

    NotFound,

    /// <summary>The search did not answer.</summary>
    Unreachable,
}

/// <summary>What « Rechercher » found: 5 places at most.</summary>
public sealed record PlaceSearch(PlaceSearchStatus Status, IReadOnlyList<WeatherPlace> Places);

/// <summary>
/// The weather from <paramref name="At"/> (UTC) for an hour, or for 6 hours further on: temperature in °C, the sky, whether it is night,
/// the wind in km/h, the rain in mm and the humidity in %.
/// </summary>
public sealed record WeatherHour(DateTimeOffset At, double Temperature, string Sky, bool Night, double Wind, double Rain, double Humidity);

/// <summary>A day at the company's time: lowest and highest temperatures in °C and the sky of the day.</summary>
public sealed record WeatherDay(DateOnly Date, double Min, double Max, string Sky);

/// <summary>
/// The forecast of a place (applications.md, rules 68 to 70): the hours from the last full hour, then the days from today at the company's
/// time; when it was read, and since when its source fails, if it does (the last forecast is kept meanwhile).
/// </summary>
public sealed record WeatherForecast(IReadOnlyList<WeatherHour> Hours, IReadOnlyList<WeatherDay> Days, DateTimeOffset ReadAt, DateTimeOffset? FailingSince = null)
{
    /// <summary>The hour that holds <paramref name="now"/>: the last one that started, while it is at most 6 hours old.</summary>
    public WeatherHour? Now(DateTimeOffset now) =>
        Hours.LastOrDefault(h => h.At <= now) is { } hour && now - hour.At < TimeSpan.FromHours(6) ? hour : null;
}
