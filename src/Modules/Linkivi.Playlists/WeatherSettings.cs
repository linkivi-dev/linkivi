using Linkivi.Weather.Contracts;

namespace Linkivi.Playlists;

/// <summary>
/// The settings of a Météo content, kept as JSON in the content (applications.md, rules 71 to 76). A setting missing from the JSON reads
/// as its default.
/// </summary>
public sealed record WeatherSettings
{
    public const string Today = "today";
    public const string Days = "days";
    public const string Celsius = "c";
    public const string Fahrenheit = "f";
    public const int DefaultSeconds = 15;

    /// <summary>The place: its name (« Lausanne »), where it is (« Vaud, Suisse ») and its point (rule 71).</summary>
    public string Location { get; init; } = "";

    public string Region { get; init; } = "";

    public double? Latitude { get; init; }

    public double? Longitude { get; init; }

    /// <summary>The name in the list; « Météo · Lausanne » when none is given.</summary>
    public string? Name { get; init; }

    /// <summary><see cref="Today"/> (the weather now, large) or <see cref="Days"/> (and the next 4 days).</summary>
    public string Presentation { get; init; } = Days;

    public bool ShowWind { get; init; } = true;

    public bool ShowRain { get; init; } = true;

    public bool ShowHumidity { get; init; }

    /// <summary>The time the forecast was read, small at the bottom.</summary>
    public bool ShowTime { get; init; } = true;

    /// <summary><see cref="Celsius"/> (°C, km/h) or <see cref="Fahrenheit"/> (°F, mph).</summary>
    public string Unit { get; init; } = Celsius;

    /// <summary>« dark », « light » or « color », as Flux RSS and the widgets.</summary>
    public string Look { get; init; } = RssSettings.Dark;

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    /// <summary>The place, when one is chosen.</summary>
    public WeatherPlace? Place =>
        Latitude is { } latitude && Longitude is { } longitude && new WeatherPlace(Location, Region, latitude, longitude) is { IsUsable: true } place ? place : null;
}
