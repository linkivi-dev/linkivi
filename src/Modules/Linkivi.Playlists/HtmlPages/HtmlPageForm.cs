using Linkivi.Ui;

namespace Linkivi.Playlists.HtmlPages;

/// <summary>
/// Reads the window of a Page HTML content (applications.md, rule 146). Field names: Name, Duration, Transition, TransitionSpeed, Reload,
/// Period, From, To.
/// </summary>
internal static class HtmlPageForm
{
    public sealed record Result(HtmlPageSettings Settings, int DurationSeconds, IReadOnlyDictionary<string, ContentError> Errors);

    public static Result Read(Func<string, string?> field, HtmlPageSettings current, int seconds, string pageName)
    {
        var errors = new Dictionary<string, ContentError>();
        if (!DurationText.TryParse(field("Duration"), out var duration) || duration is < Applications.MinSeconds or > Applications.MaxSeconds)
        {
            errors["Duration"] = ContentError.DurationInvalid;
            duration = seconds;
        }

        var name = ContentForm.NameOf(field("Name"), errors);
        var (from, to) = ContentForm.PeriodOf(field, errors);
        return new Result(
            current with
            {
                Name = name == pageName ? null : name,
                Transition = field("Transition") is SlideshowSettings.Slide or SlideshowSettings.NoTransition ? field("Transition")! : SlideshowSettings.Fade,
                TransitionSpeed = SlideshowSettings.SpeedOf(field("TransitionSpeed")),
                Reload = field("Reload") is "on" or "true",
                From = from,
                To = to,
            },
            duration,
            errors);
    }
}
