using System.Globalization;
using Linkivi.Ui;

namespace Linkivi.Playlists;

/// <summary>
/// Reads the settings of one media in the window of a slideshow: the same as an Image or Video content (applications.md, rule 40 bis).
/// Its fields end with « .{id} »: Seconds, Start, End, Plays, Sound, Volume, Fit, Background, Color, FocusX, FocusY, Motion, Period, From, To.
/// « Own.{id} », sent once per setting the media has of its own (« seconds », « sound », « fit », « motion »), tells which of the settings
/// the slideshow gives to all it does not follow; the others stay null. A setting refused is told under its field name with the « .{id} ».
/// </summary>
internal static class SlideForm
{
    public const string OwnSeconds = "seconds";
    public const string OwnSound = "sound";
    public const string OwnFit = "fit";
    public const string OwnMotion = "motion";

    /// <summary>The settings of the media <paramref name="id"/>; a <paramref name="video"/> of <paramref name="length"/> seconds (0 for an image).</summary>
    /// <param name="id">The media.</param>
    /// <param name="video">Whether the slideshow is of videos.</param>
    /// <param name="length">For a video, its length in seconds; 0 for an image, or while the video is being prepared.</param>
    /// <param name="field">The posted value of a field, or null.</param>
    /// <param name="many">The posted values of a field sent several times.</param>
    /// <param name="errors">Where a setting refused is told.</param>
    public static SlideshowMedia Read(
        Guid id, bool video, int length, Func<string, string?> field, Func<string, IReadOnlyList<string>> many, Dictionary<string, ContentError> errors)
    {
        var key = "." + id.ToString("D");
        string? Field(string name) => field(name + key);
        var own = many("Own" + key).ToHashSet(StringComparer.Ordinal);
        var media = new SlideshowMedia(id, FocusX: Percent(Field("FocusX")), FocusY: Percent(Field("FocusY")));

        var local = new Dictionary<string, ContentError>();
        var (from, to) = ContentForm.PeriodOf(Field, local);
        media = media with { From = from, To = to };
        if (own.Contains(OwnFit))
        {
            media = FitOf(media, video, Field, local);
        }

        media = video ? VideoOf(media, length, own, Field, local) : ImageOf(media, own, Field, local);
        foreach (var (name, error) in local)
        {
            errors[name + key] = error;
        }

        return media;
    }

    private static SlideshowMedia ImageOf(SlideshowMedia media, HashSet<string> own, Func<string, string?> field, Dictionary<string, ContentError> errors)
    {
        if (own.Contains(OwnMotion))
        {
            media = media with { Motion = field("Motion") is ContentSettings.ZoomIn or ContentSettings.ZoomOut ? field("Motion") : ContentSettings.NoMotion };
        }

        if (!own.Contains(OwnSeconds))
        {
            return media;
        }

        if (DurationText.TryParse(field("Seconds"), out var seconds) && seconds is >= Applications.MinSeconds and <= Applications.MaxSeconds)
        {
            return media with { Duration = seconds };
        }

        errors["Seconds"] = ContentError.DurationInvalid;
        return media;
    }

    private static SlideshowMedia VideoOf(SlideshowMedia media, int length, HashSet<string> own, Func<string, string?> field, Dictionary<string, ContentError> errors)
    {
        if (own.Contains(OwnSound))
        {
            media = media with
            {
                Volume = field("Sound") is "on" or "true" && int.TryParse(field("Volume"), NumberStyles.None, CultureInfo.InvariantCulture, out var volume)
                    ? Math.Clamp(volume, 1, 100)
                    : 0,
            };
        }

        var plays = 1;
        if (field("Plays") is { } text && (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out plays) || plays is < 1 or > ContentSettings.MaxPlays))
        {
            errors["Plays"] = ContentError.PlaysInvalid;
            plays = 1;
        }

        if (length == 0)
        {
            return media with { Plays = plays };
        }

        if (field("Start") is null && field("End") is null)
        {
            // The video got ready while the window was open: it plays whole.
            var (first, last) = media.ExtractOf(length);
            return media with { End = last == length ? null : last, Seconds = last - first, Plays = plays };
        }

        if (!DurationText.TryParse(field("Start"), out var start) || !DurationText.TryParse(field("End"), out var end) || end - start < 1 || end > length)
        {
            errors["Extract"] = ContentError.ExtractInvalid;
            return media with { Seconds = length, Plays = plays };
        }

        return media with { Start = start == 0 ? null : start, End = end == length ? null : end, Seconds = end - start, Plays = plays };
    }

    private static SlideshowMedia FitOf(SlideshowMedia media, bool video, Func<string, string?> field, Dictionary<string, ContentError> errors)
    {
        var fit = field("Fit") == ContentSettings.Fill ? ContentSettings.Fill : ContentSettings.Whole;
        var background = field("Background") is ContentSettings.Blur or ContentSettings.Black or ContentSettings.Color
            ? field("Background")
            : video ? ContentSettings.Black : ContentSettings.Blur;
        string? color = null;
        if (fit == ContentSettings.Whole && background == ContentSettings.Color)
        {
            color = ContentForm.ColorOf(field("Color"));
            if (color is null)
            {
                errors["Color"] = ContentError.ColorInvalid;
            }
        }

        return media with { Fit = fit, Background = background, BackgroundColor = color };
    }

    private static int Percent(string? text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? Math.Clamp(value, 0, 100) : 50;
}
