using System.Globalization;
using Linkivi.Ui;
using Linkivi.Weather.Contracts;

namespace Linkivi.Playlists;

/// <summary>
/// Reads the window of a Météo content (applications.md, rules 71 to 74): the settings, the duration and the settings refused. Field names:
/// Location, Region, Latitude, Longitude, Name, Duration, Presentation, Wind, Rain, Humidity, Time, Unit, Look, Period, From, To.
/// </summary>
internal static class WeatherForm
{
    public sealed record Result(WeatherSettings Settings, int DurationSeconds, IReadOnlyDictionary<string, ContentError> Errors);

    /// <param name="field">The posted value of a field, or null.</param>
    /// <param name="current">The settings saved, or the defaults for a new content.</param>
    /// <param name="seconds">The duration saved, or the default.</param>
    public static Result Read(Func<string, string?> field, WeatherSettings current, int seconds)
    {
        var errors = new Dictionary<string, ContentError>();
        var latitude = Degrees(field("Latitude"));
        var longitude = Degrees(field("Longitude"));
        var location = (field("Location") ?? "").Trim();
        var place = latitude is { } lat && longitude is { } lon ? new WeatherPlace(location, (field("Region") ?? "").Trim(), lat, lon) : null;
        if (place is not { IsUsable: true })
        {
            errors["Place"] = ContentError.PlaceMissing;
            place = null;
        }

        if (!DurationText.TryParse(field("Duration"), out var duration) || duration is < Applications.MinSeconds or > Applications.MaxSeconds)
        {
            errors["Duration"] = ContentError.DurationInvalid;
            duration = seconds;
        }

        var (from, to) = ContentForm.PeriodOf(field, errors);
        var settings = current with
        {
            Location = place?.Name ?? location,
            Region = place?.Region ?? "",
            Latitude = place is null ? null : Math.Round(place.Latitude, 4),
            Longitude = place is null ? null : Math.Round(place.Longitude, 4),
            Name = ContentForm.NameOf(field("Name"), errors),
            Presentation = field("Presentation") == WeatherSettings.Today ? WeatherSettings.Today : WeatherSettings.Days,
            ShowWind = On(field("Wind")),
            ShowRain = On(field("Rain")),
            ShowHumidity = On(field("Humidity")),
            ShowTime = On(field("Time")),
            Unit = field("Unit") == WeatherSettings.Fahrenheit ? WeatherSettings.Fahrenheit : WeatherSettings.Celsius,
            Look = field("Look") is RssSettings.Light or RssSettings.Color ? field("Look")! : RssSettings.Dark,
            From = from,
            To = to,
        };
        return new Result(settings, duration, errors);
    }

    private static double? Degrees(string? text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && double.IsFinite(value) ? value : null;

    private static bool On(string? value) => value is "on" or "true";
}
