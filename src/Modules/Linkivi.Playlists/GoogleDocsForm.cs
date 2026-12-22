using Linkivi.Ui;

namespace Linkivi.Playlists;

/// <summary>Reads the window of a Google Docs content (applications.md, rule 129 ter): Name, Layout, Speed, Seconds, Trim, Surround, Period, From, To.</summary>
internal static class GoogleDocsForm
{
    public sealed record Result(GoogleDocsSettings Settings, IReadOnlyDictionary<string, ContentError> Errors);

    /// <param name="field">The posted value of a field, or null.</param>
    /// <param name="current">The settings saved: the document and its pages stay.</param>
    public static Result Read(Func<string, string?> field, GoogleDocsSettings current)
    {
        ArgumentNullException.ThrowIfNull(current);
        var errors = new Dictionary<string, ContentError>();
        var (from, to) = ContentForm.PeriodOf(field, errors);
        var settings = current with
        {
            Name = ContentForm.NameOf(field("Name"), errors),
            From = from,
            To = to,
            Layout = field("Layout") is GoogleDocsSettings.Two or GoogleDocsSettings.One ? field("Layout")! : GoogleDocsSettings.Scroll,
            Speed = field("Speed") is GoogleDocsSettings.Slow or GoogleDocsSettings.Fast ? field("Speed")! : GoogleDocsSettings.Normal,
            Trim = field("Trim") is not null,
            Surround = field("Surround") is GoogleDocsSettings.Light or GoogleDocsSettings.Color ? field("Surround")! : GoogleDocsSettings.Dark,
        };
        if (DurationText.TryParse(field("Seconds"), out var seconds) && seconds is >= Applications.MinSeconds and <= Applications.MaxSeconds)
        {
            settings = settings with { SecondsPerPage = seconds };
        }
        else if (settings.Layout != GoogleDocsSettings.Scroll)
        {
            errors["Seconds"] = ContentError.DurationInvalid;
        }

        PagesForm.Total(settings, errors);
        return new Result(settings, errors);
    }
}
