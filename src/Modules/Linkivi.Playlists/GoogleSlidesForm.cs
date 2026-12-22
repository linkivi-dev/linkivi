namespace Linkivi.Playlists;

/// <summary>Reads the window of a Google Slides content (applications.md, rules 126 and 127); its fields are those of <see cref="PagesForm"/>.</summary>
internal static class GoogleSlidesForm
{
    public sealed record Result(GoogleSlidesSettings Settings, IReadOnlyDictionary<string, ContentError> Errors);

    /// <param name="field">The posted value of a field, or null.</param>
    /// <param name="many">The posted values of a field sent several times.</param>
    /// <param name="current">The settings saved: the presentation and its slides stay.</param>
    public static Result Read(Func<string, string?> field, Func<string, IReadOnlyList<string>> many, GoogleSlidesSettings current)
    {
        ArgumentNullException.ThrowIfNull(current);
        var errors = new Dictionary<string, ContentError>();
        var settings = PagesForm.Common(current, field, errors, ContentSettings.Blur);
        settings = PagesForm.Pages(settings, field, many, errors);
        PagesForm.Total(settings, errors);
        return new Result(settings, errors);
    }
}
