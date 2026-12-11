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

    /// <summary>
    /// What the fields of the media <paramref name="clip"/>, at <paramref name="position"/> (from 0), show: its own settings, or those the
    /// slideshow gives to all (rule 40 bis).
    /// </summary>
    public static ContentValues Of(string application, SlideshowSettings settings, SlideClip clip, int position)
    {
        var media = clip.Media;
        var (start, end) = media.ExtractOf(clip.Length);
        var volume = settings.VolumeOf(media);
        return new ContentValues(
            DurationText.Format(settings.SecondsOf(media, application)),
            settings.FitOf(media),
            settings.BackgroundOf(media, application),
            settings.ColorOf(media) ?? ContentSettings.Swatches[1],
            media.FocusX,
            media.FocusY,
            settings.MotionOf(media, position),
            DurationText.Format(start),
            DurationText.Format(end),
            media.Plays.ToString(CultureInfo.InvariantCulture),
            volume > 0,
            volume > 0 ? volume : 100,
            media.From is not null || media.To is not null,
            media.From is { } from ? ContentForm.DateText(from) : "",
            media.To is { } to ? ContentForm.DateText(to) : "",
            "");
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
