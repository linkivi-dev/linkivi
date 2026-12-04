using System.Globalization;
using Linkivi.Ui;

namespace Linkivi.Playlists.Pages;

/// <summary>What the window of a slideshow shows in the fields it shares with the other contents: saved, or posted when a setting was refused (applications.md, rule 11).</summary>
internal static class SlideshowValues
{
    public static ContentValues Of(ContentView content)
    {
        var settings = content.Slides ?? new SlideshowSettings();
        var video = content.Application == Applications.VideoSlides;
        return new ContentValues(
            DurationText.Format(settings.SecondsPerImage),
            settings.Fit,
            settings.BackgroundFor(content.Application),
            settings.BackgroundColor ?? ContentSettings.Swatches[1],
            50,
            50,
            settings.Motion,
            "",
            "",
            "1",
            video && settings.Volume > 0,
            settings.Volume > 0 ? settings.Volume : 100,
            settings.From is not null || settings.To is not null,
            settings.From is { } from ? ContentForm.DateText(from) : "",
            settings.To is { } to ? ContentForm.DateText(to) : "",
            settings.Name ?? "");
    }

    public static ContentValues Posted(Func<string, string?> field, ContentView content)
    {
        var saved = Of(content);
        return saved with
        {
            Duration = field("Seconds") ?? saved.Duration,
            Fit = field("Fit") ?? saved.Fit,
            Background = field("Background") ?? saved.Background,
            Color = field("Color") ?? saved.Color,
            Motion = field("Motion") ?? saved.Motion,
            Sound = field("Sound") is "on" or "true",
            Volume = int.TryParse(field("Volume"), NumberStyles.None, CultureInfo.InvariantCulture, out var volume) ? volume : saved.Volume,
            Period = field("Period") is "on" or "true",
            From = field("From") ?? "",
            To = field("To") ?? "",
            Name = field("Name") ?? "",
        };
    }
}
