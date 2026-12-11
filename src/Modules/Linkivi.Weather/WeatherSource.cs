using Linkivi.Weather.Contracts;

namespace Linkivi.Weather;

/// <summary>
/// What a source gave for a point: its hours (UTC, °C, km/h), until when it holds (<paramref name="Expires"/>) and when it last changed;
/// <paramref name="NotModified"/> when the source says the kept forecast is still the latest. Null from the source: no answer.
/// </summary>
internal sealed record WeatherReading(IReadOnlyList<WeatherHour> Hours, DateTimeOffset? Expires, DateTimeOffset? LastModified, bool NotModified = false);

/// <summary>The forecasts (ADR 0030): MET Norway on the web, or fixed ones for the tests and the demo (« Weather:Source »).</summary>
internal interface IWeatherSource
{
    Task<WeatherReading?> ReadAsync(double latitude, double longitude, DateTimeOffset? lastModified, CancellationToken cancellationToken);
}

/// <summary>The search of places by name (ADR 0030): OpenStreetMap's Nominatim, or fixed places. Null: no answer.</summary>
internal interface IPlaceSource
{
    Task<IReadOnlyList<WeatherPlace>?> SearchAsync(string query, string language, CancellationToken cancellationToken);
}

public sealed class WeatherOptions
{
    public const string Section = "Weather";

    /// <summary>« Web » (the default) or « Fake » for the tests and the demo.</summary>
    public string Source { get; set; } = "Web";

    /// <summary>Who calls, with a contact, as MET Norway and Nominatim ask.</summary>
    public string UserAgent { get; set; } = "Linkivi/1.0 (+https://github.com/linkivi-dev/linkivi)";

    public int TimeoutSeconds { get; set; } = 10;
}
