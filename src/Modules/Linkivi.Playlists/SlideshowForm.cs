using System.Globalization;
using Linkivi.Ui;

namespace Linkivi.Playlists;

/// <summary>
/// Reads the window of a Diaporama images or Diaporama vidéos content: the settings, the length they give (computed, rules 31 and 32)
/// and the settings refused (rule 11). Field names: Media (once per media, in order), Start.{id}, End.{id}, FocusX.{id}, FocusY.{id}, Seconds,
/// Order, Transition, Motion, Fit, Background, Color, Sound, Volume, Period, From, To, Name.
/// </summary>
internal static class SlideshowForm
{
    public sealed record Result(SlideshowSettings Settings, int TotalSeconds, IReadOnlyDictionary<string, ContentError> Errors);

    /// <param name="field">The posted value of a field, or null.</param>
    /// <param name="many">The posted values of a field sent several times.</param>
    /// <param name="application">Diaporama images or Diaporama vidéos.</param>
    /// <param name="lengths">The length in seconds of each video that exists and is ready; a media not in it is left out.</param>
    /// <param name="current">The settings saved, whose media stay when the form names none that exists.</param>
    public static Result Read(
        Func<string, string?> field, Func<string, IReadOnlyList<string>> many, string application, IReadOnlyDictionary<Guid, int> lengths, SlideshowSettings current)
    {
        var errors = new Dictionary<string, ContentError>();
        var video = application == Applications.VideoSlides;
        var fit = field("Fit") == ContentSettings.Fill ? ContentSettings.Fill : ContentSettings.Whole;
        var background = field("Background") is ContentSettings.Blur or ContentSettings.Black or ContentSettings.Color ? field("Background") : null;
        string? color = null;
        if (fit == ContentSettings.Whole && background == ContentSettings.Color)
        {
            color = ContentForm.ColorOf(field("Color"));
            if (color is null)
            {
                errors["Color"] = ContentError.ColorInvalid;
            }
        }

        var media = MediaOf(field, many, video, lengths, errors);
        var seconds = current.SecondsPerImage;
        if (!video && (!DurationText.TryParse(field("Seconds"), out seconds) || seconds is < Applications.MinSeconds or > Applications.MaxSeconds))
        {
            errors["Seconds"] = ContentError.DurationInvalid;
            seconds = current.SecondsPerImage;
        }

        var (from, to) = ContentForm.PeriodOf(field, errors);
        var keepsBackground = fit == ContentSettings.Fill;
        var settings = current with
        {
            Media = media,
            SecondsPerImage = seconds,
            Order = field("Order") == SlideshowSettings.Random ? SlideshowSettings.Random : SlideshowSettings.Sequence,
            Transition = TransitionOf(field("Transition"), video),
            Motion = !video && field("Motion") is ContentSettings.ZoomIn or ContentSettings.ZoomOut or SlideshowSettings.Alternate ? field("Motion")! : ContentSettings.NoMotion,
            Fit = fit,
            Background = keepsBackground ? current.Background : background == (video ? ContentSettings.Black : ContentSettings.Blur) ? null : background,
            BackgroundColor = keepsBackground ? current.BackgroundColor : color,
            Volume = video && field("Sound") is "on" or "true" && int.TryParse(field("Volume"), NumberStyles.None, CultureInfo.InvariantCulture, out var volume) ? Math.Clamp(volume, 1, 100) : 0,
            From = from,
            To = to,
            Name = ContentForm.NameOf(field("Name"), errors),
        };

        var total = settings.TotalSeconds(application);
        if (total > Applications.MaxSeconds && !errors.ContainsKey("Seconds"))
        {
            errors["Total"] = ContentError.SlideshowTooLong;
        }

        return new Result(settings, total, errors);
    }

    /// <summary>
    /// The media of the form that exist, in the order posted, each once (rule 29). An extract of a video is told wrong under
    /// « Extract.{id} » when it is empty or goes past the end of the video (rule 32).
    /// </summary>
    private static List<SlideshowMedia> MediaOf(
        Func<string, string?> field, Func<string, IReadOnlyList<string>> many, bool video, IReadOnlyDictionary<Guid, int> lengths, Dictionary<string, ContentError> errors)
    {
        var ids = many("Media").Select(text => Guid.TryParse(text, out var id) ? id : (Guid?)null).OfType<Guid>().Distinct().Where(lengths.ContainsKey).ToList();
        if (ids.Count == 0)
        {
            errors["Media"] = ContentError.NoMedia;
        }
        else if (ids.Count > SlideshowSettings.MaxMedia)
        {
            errors["Media"] = ContentError.TooManyMedia;
            ids = ids.Take(SlideshowSettings.MaxMedia).ToList();
        }

        var media = new List<SlideshowMedia>();
        foreach (var id in ids)
        {
            var key = id.ToString("D");
            var (x, y) = (Percent(field("FocusX." + key)), Percent(field("FocusY." + key)));
            if (!video)
            {
                media.Add(new SlideshowMedia(id, FocusX: x, FocusY: y));
                continue;
            }

            var length = lengths[id];
            if (!DurationText.TryParse(field("Start." + key), out var start) || !DurationText.TryParse(field("End." + key), out var end) || end - start < 1 || end > length)
            {
                errors["Extract." + key] = ContentError.ExtractInvalid;
                media.Add(new SlideshowMedia(id, Seconds: length));
                continue;
            }

            media.Add(new SlideshowMedia(id, start == 0 ? null : start, end == length ? null : end, Seconds: end - start));
        }

        return media;
    }

    private static string? TransitionOf(string? text, bool video) => video
        ? text is SlideshowSettings.FadeBlack ? text : null
        : text is SlideshowSettings.Slide or SlideshowSettings.NoTransition ? text : null;

    private static int Percent(string? text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? Math.Clamp(value, 0, 100) : 50;
}
