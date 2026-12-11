using System.Globalization;
using Linkivi.Ui;

namespace Linkivi.Playlists.Pages;

/// <summary>
/// What the window of a Météo content shows in its fields: the saved settings, or what the person posted when a setting was refused
/// (applications.md, rules 71 to 74). Field names are those read by <see cref="WeatherForm"/>.
/// </summary>
public sealed record WeatherValues(
    string Location, string Region, double? Latitude, double? Longitude, string Name, string Duration, string Presentation, bool Wind, bool Rain,
    bool Humidity, bool Time, string Unit, string Look, bool Period, string From, string To)
{
    public static WeatherValues Of(WeatherSettings settings, int seconds) => new(
        settings.Location,
        settings.Region,
        settings.Latitude,
        settings.Longitude,
        settings.Name ?? "",
        DurationText.Format(seconds),
        settings.Presentation,
        settings.ShowWind,
        settings.ShowRain,
        settings.ShowHumidity,
        settings.ShowTime,
        settings.Unit,
        settings.Look,
        settings.From is not null || settings.To is not null,
        settings.From is { } from ? ContentForm.DateText(from) : "",
        settings.To is { } to ? ContentForm.DateText(to) : "");

    public static WeatherValues Posted(Func<string, string?> field) => new(
        field("Location") ?? "",
        field("Region") ?? "",
        Degrees(field("Latitude")),
        Degrees(field("Longitude")),
        field("Name") ?? "",
        field("Duration") ?? "",
        field("Presentation") ?? WeatherSettings.Days,
        On(field("Wind")),
        On(field("Rain")),
        On(field("Humidity")),
        On(field("Time")),
        field("Unit") ?? WeatherSettings.Celsius,
        field("Look") ?? RssSettings.Dark,
        On(field("Period")),
        field("From") ?? "",
        field("To") ?? "");

    private static double? Degrees(string? text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && double.IsFinite(value) ? value : null;

    private static bool On(string? value) => value is "on" or "true";
}
