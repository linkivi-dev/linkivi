using System.Globalization;
using System.Text.RegularExpressions;
using Linkivi.Ui;

namespace Linkivi.Playlists;

/// <summary>A setting refused, shown under its field (spec applications.md, rule 11).</summary>
public enum ContentError
{
    DurationInvalid,
    ExtractInvalid,
    VideoTooLong,
    PlaysInvalid,
    ColorInvalid,
    DateInvalid,
    PeriodInverted,
    NameTooLong,
    NoMedia,
    TooManyMedia,
    SlideshowTooLong,
    AddressInvalid,
    NotAFeed,
    ArticlesInvalid,
    RssTooLong,
    PlaceMissing,
    NoPage,
    PagesTooLong,
    RangeInvalid,
    RowsInvalid,
    TableTooLong,
}

/// <summary>
/// Reads the window of an Image or Video content: the settings, the duration (typed for an image, computed for a
/// video, rules 3 and 4) and the settings refused. Field names: Duration, Fit, Background, Color, FocusX, FocusY,
/// Motion, Start, End, Plays, Sound, Volume, Period, From, To, Name.
/// </summary>
internal static partial class ContentForm
{
    public sealed record Result(ContentSettings Settings, int DurationSeconds, IReadOnlyDictionary<string, ContentError> Errors);

    /// <param name="field">The posted value of a field, or null.</param>
    /// <param name="application">Image or Video.</param>
    /// <param name="current">The settings saved, whose media stays.</param>
    /// <param name="videoLength">For a video, its length in seconds; 0 while it is being prepared.</param>
    public static Result Read(Func<string, string?> field, string application, ContentSettings current, int videoLength)
    {
        var errors = new Dictionary<string, ContentError>();
        var video = application == Applications.Video;
        var fit = field("Fit") == ContentSettings.Fill ? ContentSettings.Fill : ContentSettings.Whole;
        var background = field("Background") is ContentSettings.Blur or ContentSettings.Black or ContentSettings.Color ? field("Background") : null;
        string? color = null;
        if (fit == ContentSettings.Whole && background == ContentSettings.Color)
        {
            color = ColorOf(field("Color"));
            if (color is null)
            {
                errors["Color"] = ContentError.ColorInvalid;
            }
        }

        var keepsBackground = fit == ContentSettings.Fill;
        var settings = current with
        {
            Fit = fit,
            Background = keepsBackground ? current.Background : background == (video ? ContentSettings.Black : ContentSettings.Blur) ? null : background,
            BackgroundColor = keepsBackground ? current.BackgroundColor : color,
            FocusX = Percent(field("FocusX")),
            FocusY = Percent(field("FocusY")),
            Motion = !video && field("Motion") is ContentSettings.ZoomIn or ContentSettings.ZoomOut ? field("Motion")! : ContentSettings.NoMotion,
            Name = NameOf(field("Name"), errors),
        };
        settings = PeriodOf(settings, field, errors);

        int duration;
        if (video)
        {
            (settings, duration) = VideoOf(settings, field, videoLength, errors);
        }
        else if (!DurationText.TryParse(field("Duration"), out duration) || duration is < Applications.MinSeconds or > Applications.MaxSeconds)
        {
            errors["Duration"] = ContentError.DurationInvalid;
        }

        return new Result(settings, duration, errors);
    }

    /// <summary>« #0b1f3a » or « 0B1F3A » becomes « #0B1F3A »; null when it is not a colour.</summary>
    public static string? ColorOf(string? text)
    {
        var trimmed = (text ?? "").Trim().TrimStart('#');
        return HexColor().IsMatch(trimmed) ? "#" + trimmed.ToUpperInvariant() : null;
    }

    /// <summary>« 1.12.2026 », « 1/12/2026 », « 1-12-2026 » or « 2026-12-01 ».</summary>
    public static bool TryParseDate(string? text, out DateOnly date)
    {
        var trimmed = (text ?? "").Trim();
        return DateOnly.TryParseExact(trimmed, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date)
            || DateOnly.TryParseExact(trimmed.Replace('/', '.').Replace('-', '.'), ["d.M.yyyy", "dd.MM.yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }

    public static string DateText(DateOnly date) => date.ToString("d.M.yyyy", CultureInfo.InvariantCulture);

    private static (ContentSettings, int) VideoOf(ContentSettings settings, Func<string, string?> field, int length, Dictionary<string, ContentError> errors)
    {
        var volume = field("Sound") is "on" or "true" && int.TryParse(field("Volume"), NumberStyles.None, CultureInfo.InvariantCulture, out var v) ? Math.Clamp(v, 1, 100) : 0;
        if (!int.TryParse(field("Plays"), NumberStyles.None, CultureInfo.InvariantCulture, out var plays) || plays is < 1 or > ContentSettings.MaxPlays)
        {
            errors["Plays"] = ContentError.PlaysInvalid;
            plays = settings.Plays;
        }

        if (length == 0)
        {
            // Being prepared: the extract is set once the video is there (rule 135).
            return (settings with { Plays = plays, Volume = volume }, 0);
        }

        if (field("Start") is null && field("End") is null)
        {
            // The video got ready while the window was open: its extract stays, within 60 minutes.
            settings = settings with { Plays = plays, Volume = volume };
            settings = settings.VideoSeconds(length) > Applications.MaxSeconds ? settings with { End = (settings.Start ?? 0) + (Applications.MaxSeconds / plays) } : settings;
            return (settings, settings.VideoSeconds(length));
        }

        if (!DurationText.TryParse(field("Start"), out var start) || !DurationText.TryParse(field("End"), out var end) || end - start < 1 || end > length)
        {
            errors["Extract"] = ContentError.ExtractInvalid;
            return (settings with { Plays = plays, Volume = volume }, 0);
        }

        var seconds = (end - start) * plays;
        if (seconds > Applications.MaxSeconds)
        {
            errors["Extract"] = ContentError.VideoTooLong;
        }

        return (settings with
        {
            Start = start == 0 ? null : start,
            End = end == length ? null : end,
            Plays = plays,
            Volume = volume,
        }, seconds);
    }

    private static ContentSettings PeriodOf(ContentSettings settings, Func<string, string?> field, Dictionary<string, ContentError> errors)
    {
        var (from, to) = PeriodOf(field, errors);
        return settings with { From = from, To = to };
    }

    /// <summary>The days of the « Period » field group (applications.md, rule 8): none when it is off; a refused date is told under « Period ».</summary>
    public static (DateOnly? From, DateOnly? To) PeriodOf(Func<string, string?> field, Dictionary<string, ContentError> errors)
    {
        if (field("Period") is not ("on" or "true"))
        {
            return (null, null);
        }

        DateOnly? from = null;
        DateOnly? to = null;
        foreach (var (key, set) in new (string, Action<DateOnly?>)[] { ("From", d => from = d), ("To", d => to = d) })
        {
            var text = field(key);
            if (string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            if (TryParseDate(text, out var date))
            {
                set(date);
            }
            else
            {
                errors["Period"] = ContentError.DateInvalid;
            }
        }

        if (from > to)
        {
            errors["Period"] = ContentError.PeriodInverted;
        }

        return (from, to);
    }

    public static string? NameOf(string? text, Dictionary<string, ContentError> errors)
    {
        var name = text?.Trim();
        if (name?.Length > ContentSettings.NameMaxLength)
        {
            errors["Name"] = ContentError.NameTooLong;
        }

        return string.IsNullOrEmpty(name) ? null : name;
    }

    private static int Percent(string? text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? Math.Clamp(value, 0, 100) : 50;

    [GeneratedRegex("^[0-9A-Fa-f]{6}$")]
    private static partial Regex HexColor();
}
