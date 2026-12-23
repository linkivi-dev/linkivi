using System.Globalization;
using Linkivi.Ui;

namespace Linkivi.Playlists;

/// <summary>
/// The fields the windows of a Canva content and of a Google Slides content share (applications.md, rules 90, 91 and 126): Pages (« all » or
/// « some »), Page (the numbers chosen), Seconds, Transition, TransitionSpeed, Fit, Background, Color, Period, From, To, Name.
/// </summary>
internal static class PagesForm
{
    /// <summary>The name, the period and the framing. <paramref name="usual"/> is the background a content has unless another is chosen.</summary>
    public static T Common<T>(T settings, Func<string, string?> field, Dictionary<string, ContentError> errors, string usual)
        where T : PagesSettings
    {
        var (from, to) = ContentForm.PeriodOf(field, errors);
        settings = settings with { Name = ContentForm.NameOf(field("Name"), errors), From = from, To = to };
        if (field("Fit") == ContentSettings.Fill)
        {
            return settings with { Fit = ContentSettings.Fill };
        }

        var background = field("Background") is ContentSettings.Blur or ContentSettings.Black or ContentSettings.Color ? field("Background") : null;
        string? color = null;
        if (background == ContentSettings.Color && (color = ContentForm.ColorOf(field("Color"))) is null)
        {
            errors["Color"] = ContentError.ColorInvalid;
        }

        return settings with { Fit = ContentSettings.Whole, Background = background == usual ? null : background, BackgroundColor = color };
    }

    /// <summary>The pages that pass, their duration and the transition; a choice without page is refused.</summary>
    public static T Pages<T>(T settings, Func<string, string?> field, Func<string, IReadOnlyList<string>> many, Dictionary<string, ContentError> errors)
        where T : PagesSettings
    {
        var all = field("Pages") != "some";
        var chosen = all ? [] : many("Page").Select(text => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0)
            .Where(n => n >= 1 && n <= settings.Count).Distinct().Order().ToList();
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
            TransitionSpeed = SlideshowSettings.SpeedOf(field("TransitionSpeed")),
        };
    }

    /// <summary>60 minutes at most, as every content.</summary>
    public static void Total(PagesSettings settings, Dictionary<string, ContentError> errors)
    {
        if (settings.TotalSeconds > Applications.MaxSeconds)
        {
            errors["Total"] = ContentError.PagesTooLong;
        }
    }
}
