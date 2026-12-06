using System.Globalization;
using Linkivi.Feeds.Contracts;
using Linkivi.Ui;

namespace Linkivi.Playlists;

/// <summary>
/// Reads the window of a Flux RSS content (applications.md, rules 48 to 54): the settings, the length they give and the settings refused.
/// Field names: Address, Name, Presentation, Articles, Seconds, Image, Summary, Date, Source, Qr, Look, Period, From, To. Whether the
/// address is really a feed is checked by the page, which reads it.
/// </summary>
internal static class RssForm
{
    public sealed record Result(RssSettings Settings, int TotalSeconds, IReadOnlyDictionary<string, ContentError> Errors);

    /// <param name="field">The posted value of a field, or null.</param>
    /// <param name="current">The settings saved, or the defaults for a new content.</param>
    public static Result Read(Func<string, string?> field, RssSettings current)
    {
        var errors = new Dictionary<string, ContentError>();
        var address = FeedAddress.Normalize(field("Address"));
        if (address is null)
        {
            errors["Address"] = ContentError.AddressInvalid;
        }

        var articles = current.Articles;
        if (!int.TryParse(field("Articles"), NumberStyles.None, CultureInfo.InvariantCulture, out articles) || articles is < RssSettings.MinArticles or > RssSettings.MaxArticles)
        {
            errors["Articles"] = ContentError.ArticlesInvalid;
            articles = current.Articles;
        }

        if (!DurationText.TryParse(field("Seconds"), out var seconds) || seconds is < Applications.MinSeconds or > Applications.MaxSeconds)
        {
            errors["Seconds"] = ContentError.DurationInvalid;
            seconds = current.SecondsPerArticle;
        }

        var (from, to) = ContentForm.PeriodOf(field, errors);
        var settings = current with
        {
            Address = address ?? field("Address")?.Trim() ?? "",
            Name = ContentForm.NameOf(field("Name"), errors),
            Presentation = field("Presentation") is RssSettings.List or RssSettings.Cover ? field("Presentation")! : RssSettings.Article,
            Articles = articles,
            SecondsPerArticle = seconds,
            ShowImage = On(field("Image")),
            ShowSummary = On(field("Summary")),
            ShowDate = On(field("Date")),
            ShowSource = On(field("Source")),
            Qr = On(field("Qr")),
            Look = field("Look") is RssSettings.Light or RssSettings.Color ? field("Look")! : RssSettings.Dark,
            From = from,
            To = to,
        };
        if (settings.TotalSeconds > Applications.MaxSeconds && !errors.ContainsKey("Articles") && !errors.ContainsKey("Seconds"))
        {
            errors["Total"] = ContentError.RssTooLong;
        }

        return new Result(settings, settings.TotalSeconds, errors);
    }

    private static bool On(string? value) => value is "on" or "true";
}
