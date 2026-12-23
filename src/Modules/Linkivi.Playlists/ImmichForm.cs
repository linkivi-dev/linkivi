using System.Globalization;
using Linkivi.Ui;

namespace Linkivi.Playlists;

/// <summary>
/// Reads the window of an « Album Immich » content (applications.md, rules 109 to 111). Field names: Name, Choice (recent or all), Count,
/// Order, Seconds, Sound, Volume, Transition, TransitionSpeed, Fit, Background, Color, From, To, Checked once per item ticked in the strip and Listed once per item
/// the strip showed: an item copied after the window was opened keeps its tick.
/// </summary>
internal static class ImmichForm
{
    public sealed record Result(ImmichSettings Settings, IReadOnlyDictionary<string, ContentError> Errors);

    public static Result Read(Func<string, string?> field, Func<string, IReadOnlyList<string>> many, ImmichSettings current)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(many);
        ArgumentNullException.ThrowIfNull(current);
        var errors = new Dictionary<string, ContentError>();
        var all = field("Choice") == "all";
        var count = current.Count;
        if (!all && (!int.TryParse(field("Count"), NumberStyles.None, CultureInfo.InvariantCulture, out count) || count is < 1 or > Immich.Contracts.IImmichCopies.MaxItems))
        {
            errors["Count"] = ContentError.TooManyMedia;
            count = current.Count;
        }

        if (!DurationText.TryParse(field("Seconds"), out var seconds) || seconds is < Applications.MinSeconds or > Applications.MaxSeconds)
        {
            errors["Seconds"] = ContentError.DurationInvalid;
            seconds = current.SecondsPerPhoto;
        }

        var ticked = many("Checked").ToHashSet();
        var listed = many("Listed").ToHashSet();
        var (from, to) = ContentForm.PeriodOf(field, errors);
        var fit = field("Fit") == ContentSettings.Fill ? ContentSettings.Fill : ContentSettings.Whole;
        var background = field("Background") is ContentSettings.Blur or ContentSettings.Black ? field("Background") : null;
        var settings = current with
        {
            Name = ContentForm.NameOf(field("Name"), errors),
            All = all,
            Count = count,
            Order = field("Order") is ImmichSettings.Oldest or SlideshowSettings.Random ? field("Order")! : ImmichSettings.Recent,
            SecondsPerPhoto = seconds,
            Volume = field("Sound") is "on" or "true" && int.TryParse(field("Volume"), NumberStyles.None, CultureInfo.InvariantCulture, out var v) ? Math.Clamp(v, 1, 100) : 0,
            Transition = field("Transition") is SlideshowSettings.Slide or SlideshowSettings.NoTransition ? field("Transition")! : SlideshowSettings.Fade,
            TransitionSpeed = SlideshowSettings.SpeedOf(field("TransitionSpeed")),
            Fit = fit,
            Background = fit == ContentSettings.Fill ? null : background,
            BackgroundColor = null,
            From = from,
            To = to,
            Unchecked = field("Strip") == "on"
                ? current.Unchecked.Where(id => !listed.Contains(id)).Concat(listed.Where(id => !ticked.Contains(id))).Distinct().ToList()
                : current.Unchecked,
        };
        if (settings.Items.Count > 0 && settings.Played.Count == 0)
        {
            errors["Checked"] = ContentError.NoMedia;
        }

        if (settings.TotalSeconds > Applications.MaxSeconds)
        {
            errors["Total"] = ContentError.SlideshowTooLong;
        }

        return new Result(settings, errors);
    }
}
