using System.Globalization;
using Linkivi.Ui;

namespace Linkivi.Playlists;

/// <summary>
/// Reads the window of a Canva content (applications.md, rules 89 to 91 and 99): the settings and the settings refused. Field names: Mode
/// (« still » or « animated »), Name, Pages
/// (« all » or « some »), Page (the numbers chosen), Seconds, Transition, Sound, Volume, Plays, Period, From, To, Fit, Background, Color.
/// </summary>
internal static class CanvaForm
{
    public sealed record Result(CanvaSettings Settings, IReadOnlyDictionary<string, ContentError> Errors);

    /// <param name="field">The posted value of a field, or null.</param>
    /// <param name="many">The posted values of a field sent several times.</param>
    /// <param name="current">The settings saved: the design and its pages stay.</param>
    public static Result Read(Func<string, string?> field, Func<string, IReadOnlyList<string>> many, CanvaSettings current)
    {
        ArgumentNullException.ThrowIfNull(current);
        var errors = new Dictionary<string, ContentError>();
        var settings = current with { Name = ContentForm.NameOf(field("Name"), errors), Animated = AnimatedOf(field(ModeField)) ?? current.AnimatedShown };
        settings = Framed(settings, field, errors);
        var (from, to) = ContentForm.PeriodOf(field, errors);
        settings = settings with { From = from, To = to };
        settings = current.IsVideo ? Video(settings, field, errors) : Pages(settings, field, many, errors);
        if (settings.TotalSeconds > Applications.MaxSeconds)
        {
            errors["Total"] = ContentError.PagesTooLong;
        }

        return new Result(settings, errors);
    }

    public const string ModeField = "Mode";

    public const string Still = "still";

    public const string Animate = "animated";

    /// <summary>« Image fixe » or « Animé » as posted (rule 99); null when the field was not sent.</summary>
    public static bool? AnimatedOf(string? mode) => mode switch
    {
        Animate => true,
        Still => false,
        _ => null,
    };

    private static CanvaSettings Pages(CanvaSettings settings, Func<string, string?> field, Func<string, IReadOnlyList<string>> many, Dictionary<string, ContentError> errors)
    {
        var count = settings.Pages.Count > 0 ? settings.Pages.Count : settings.PageCount;
        var all = field("Pages") != "some";
        var chosen = all ? [] : many("Page").Select(text => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0)
            .Where(n => n >= 1 && n <= count).Distinct().Order().ToList();
        if (!all && chosen.Count == 0)
        {
            errors["Pages"] = ContentError.NoPage;
        }

        if (!DurationText.TryParse(field("Seconds"), out var seconds) || seconds is < Applications.MinSeconds or > Applications.MaxSeconds)
        {
            errors["Seconds"] = ContentError.DurationInvalid;
            seconds = settings.SecondsPerPage;
        }

        return settings with
        {
            AllPages = all || chosen.Count == 0,
            Chosen = all || chosen.Count == 0 ? [] : chosen,
            SecondsPerPage = seconds,
            Transition = field("Transition") is SlideshowSettings.Slide or SlideshowSettings.NoTransition ? field("Transition")! : SlideshowSettings.Fade,
        };
    }

    private static CanvaSettings Video(CanvaSettings settings, Func<string, string?> field, Dictionary<string, ContentError> errors)
    {
        var volume = field("Sound") is "on" or "true" && int.TryParse(field("Volume"), NumberStyles.None, CultureInfo.InvariantCulture, out var v) ? Math.Clamp(v, 1, 100) : 0;
        if (!int.TryParse(field("Plays"), NumberStyles.None, CultureInfo.InvariantCulture, out var plays) || plays is < 1 or > ContentSettings.MaxPlays)
        {
            errors["Plays"] = ContentError.PlaysInvalid;
            plays = settings.Plays;
        }

        return settings with { Volume = volume, Plays = plays };
    }

    /// <summary>The page or the video whole over a background (blurred, black, a colour), or filling the screen (rule 91, as an image, rule 5).</summary>
    private static CanvaSettings Framed(CanvaSettings settings, Func<string, string?> field, Dictionary<string, ContentError> errors)
    {
        var fit = field("Fit") == ContentSettings.Fill ? ContentSettings.Fill : ContentSettings.Whole;
        if (fit == ContentSettings.Fill)
        {
            return settings with { Fit = fit };
        }

        var background = field("Background") is ContentSettings.Blur or ContentSettings.Black or ContentSettings.Color ? field("Background") : null;
        string? color = null;
        if (background == ContentSettings.Color && (color = ContentForm.ColorOf(field("Color"))) is null)
        {
            errors["Color"] = ContentError.ColorInvalid;
        }

        var usual = settings.IsVideo ? ContentSettings.Black : ContentSettings.Blur;
        return settings with { Fit = fit, Background = background == usual ? null : background, BackgroundColor = color };
    }
}
