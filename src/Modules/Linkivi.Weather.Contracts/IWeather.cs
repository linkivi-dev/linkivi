namespace Linkivi.Weather.Contracts;

/// <summary>
/// The weather of the Météo application (applications.md, rules 61 to 70; ADR 0030): places found by name, forecasts read by the server
/// from MET Norway and kept per point; the screens never reach the source.
/// </summary>
public interface IWeather
{
    /// <summary>The places whose name looks like <paramref name="query"/>, in <paramref name="language"/> (« fr », « en »): 5 at most.</summary>
    Task<PlaceSearch> SearchAsync(string? query, string language, CancellationToken cancellationToken = default);

    /// <summary>
    /// The forecast of the point, read again when the source says it is out of date; while the source fails, the last one it gave. The
    /// days are cut at <paramref name="zone"/>'s midnight. Null when the point never got a forecast.
    /// </summary>
    Task<WeatherForecast?> ForecastAsync(double latitude, double longitude, TimeZoneInfo zone, CancellationToken cancellationToken = default);

    /// <summary>
    /// Since when the source fails for each of these points (<see cref="WeatherPoint.KeyOf"/>), among those read since the server started;
    /// the others are left out. Reads nothing (applications.md, rule 75).
    /// </summary>
    IReadOnlyDictionary<string, DateTimeOffset> Failing(IEnumerable<string> keys);
}
