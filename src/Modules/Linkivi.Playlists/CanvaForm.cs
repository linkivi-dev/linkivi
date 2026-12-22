using System.Globalization;

namespace Linkivi.Playlists;

/// <summary>
/// Reads the window of a Canva content (applications.md, rules 89 to 91 and 99): the settings and the settings refused. Field names: those of
/// <see cref="PagesForm"/>, and Mode (« still » or « animated »), Sound, Volume, Plays.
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
        var settings = PagesForm.Common(
            current with { Animated = AnimatedOf(field(ModeField)) ?? current.AnimatedShown }, field, errors, current.IsVideo ? ContentSettings.Black : ContentSettings.Blur);
        settings = current.IsVideo ? Video(settings, field, errors) : PagesForm.Pages(settings, field, many, errors);
        PagesForm.Total(settings, errors);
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
}
