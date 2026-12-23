using System.Globalization;
using Linkivi.Ui;

namespace Linkivi.Playlists;

/// <summary>
/// Reads the window of a Google Drive content (applications.md, rule 130 ter). Field names: File once per file kept, in order, Passes once per file
/// ticked, Order, Seconds, Sound, Volume, Transition, TransitionSpeed, Fit, Background, Color, Period, From, To, Name.
/// </summary>
internal static class GoogleDriveForm
{
    public sealed record Result(GoogleDriveSettings Settings, IReadOnlyDictionary<string, ContentError> Errors);

    /// <param name="field">The posted value of a field, or null.</param>
    /// <param name="many">The posted values of a field sent several times.</param>
    /// <param name="current">The settings saved: a file that is not there is ignored.</param>
    public static Result Read(Func<string, string?> field, Func<string, IReadOnlyList<string>> many, GoogleDriveSettings current)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(many);
        ArgumentNullException.ThrowIfNull(current);
        var errors = new Dictionary<string, ContentError>();
        var known = current.Files.ToDictionary(f => f.FileId);
        var ticked = many("Passes").ToHashSet();
        var files = many("File").Distinct().Where(known.ContainsKey).Select(id => known[id] with { Out = !ticked.Contains(id) }).ToList();
        if (files.All(f => f.Out))
        {
            errors["Files"] = ContentError.NoMedia;
        }

        if (!DurationText.TryParse(field("Seconds"), out var seconds) || seconds is < Applications.MinSeconds or > Applications.MaxSeconds)
        {
            errors["Seconds"] = ContentError.DurationInvalid;
            seconds = current.SecondsPerImage;
        }

        var (from, to) = ContentForm.PeriodOf(field, errors);
        var fill = field("Fit") == ContentSettings.Fill;
        var background = !fill && field("Background") is ContentSettings.Black or ContentSettings.Color ? field("Background") : null;
        var color = background == ContentSettings.Color ? ContentForm.ColorOf(field("Color")) : null;
        if (background == ContentSettings.Color && color is null)
        {
            errors["Color"] = ContentError.ColorInvalid;
        }

        var settings = current with
        {
            Files = files,
            Name = ContentForm.NameOf(field("Name"), errors),
            Order = field("Order") == SlideshowSettings.Random ? SlideshowSettings.Random : SlideshowSettings.Sequence,
            SecondsPerImage = seconds,
            Volume = field("Sound") is "on" or "true" && int.TryParse(field("Volume"), NumberStyles.None, CultureInfo.InvariantCulture, out var volume) ? Math.Clamp(volume, 1, 100) : 0,
            Transition = field("Transition") is SlideshowSettings.Slide or SlideshowSettings.NoTransition ? field("Transition")! : SlideshowSettings.Fade,
            TransitionSpeed = SlideshowSettings.SpeedOf(field("TransitionSpeed")),
            Fit = fill ? ContentSettings.Fill : ContentSettings.Whole,
            Background = background,
            BackgroundColor = color,
            From = from,
            To = to,
        };
        if (settings.TooMuch)
        {
            errors["Total"] = settings.Played.Count > GoogleDriveSettings.MaxFiles ? ContentError.TooManyMedia : ContentError.SlideshowTooLong;
        }

        return new Result(settings, errors);
    }
}
