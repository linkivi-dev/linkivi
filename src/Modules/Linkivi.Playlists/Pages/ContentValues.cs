using System.Globalization;
using Linkivi.Ui;

namespace Linkivi.Playlists.Pages;

/// <summary>
/// What the window of a content shows in its fields: the saved settings, or what the person posted when a setting was
/// refused (applications.md, rule 11). Field names are those read by <see cref="ContentForm"/>.
/// </summary>
public sealed record ContentValues(
    string Duration, string Fit, string Background, string Color, int FocusX, int FocusY, string Motion,
    string Start, string End, string Plays, bool Sound, int Volume, bool Period, string From, string To, string Name)
{
    public static ContentValues Of(ContentView content)
    {
        var settings = content.Settings;
        var (start, end) = settings.ExtractOf(content.VideoLength);
        return new ContentValues(
            DurationText.Format(content.DurationSeconds),
            settings.Fit,
            settings.BackgroundFor(content.Application),
            settings.BackgroundColor ?? ContentSettings.Swatches[1],
            settings.FocusX,
            settings.FocusY,
            settings.Motion,
            DurationText.Format(start),
            DurationText.Format(end),
            settings.Plays.ToString(CultureInfo.InvariantCulture),
            settings.Volume > 0,
            settings.Volume > 0 ? settings.Volume : 100,
            settings.From is not null || settings.To is not null,
            settings.From is { } from ? ContentForm.DateText(from) : "",
            settings.To is { } to ? ContentForm.DateText(to) : "",
            settings.Name ?? "");
    }

    /// <summary>What was posted, over the saved values for a field that was not sent.</summary>
    public static ContentValues Posted(Func<string, string?> field, ContentView content)
    {
        var saved = Of(content);
        int Number(string key, int fallback) => int.TryParse(field(key), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : fallback;
        return new ContentValues(
            field("Duration") ?? saved.Duration,
            field("Fit") ?? saved.Fit,
            field("Background") ?? saved.Background,
            field("Color") ?? saved.Color,
            Number("FocusX", saved.FocusX),
            Number("FocusY", saved.FocusY),
            field("Motion") ?? saved.Motion,
            field("Start") ?? saved.Start,
            field("End") ?? saved.End,
            field("Plays") ?? saved.Plays,
            field("Sound") is "on" or "true",
            Number("Volume", saved.Volume),
            field("Period") is "on" or "true",
            field("From") ?? "",
            field("To") ?? "",
            field("Name") ?? "");
    }
}
