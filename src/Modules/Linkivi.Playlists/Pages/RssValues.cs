using System.Globalization;
using Linkivi.Ui;

namespace Linkivi.Playlists.Pages;

/// <summary>
/// What the window of a Flux RSS content shows in its fields: the saved settings, or what the person posted when a setting was refused
/// or « Vérifier » was pressed (applications.md, rules 48 and 53). Field names are those read by <see cref="RssForm"/>.
/// </summary>
public sealed record RssValues(
    string Address, string Name, string Presentation, string Articles, string Seconds, bool Image, bool Summary, bool Date, bool Source,
    bool Qr, string Look, bool Period, string From, string To)
{
    public static RssValues Of(RssSettings settings) => new(
        settings.Address,
        settings.Name ?? "",
        settings.Presentation,
        settings.Articles.ToString(CultureInfo.InvariantCulture),
        DurationText.Format(settings.SecondsPerArticle),
        settings.ShowImage,
        settings.ShowSummary,
        settings.ShowDate,
        settings.ShowSource,
        settings.Qr,
        settings.Look,
        settings.From is not null || settings.To is not null,
        settings.From is { } from ? ContentForm.DateText(from) : "",
        settings.To is { } to ? ContentForm.DateText(to) : "");

    public static RssValues Posted(Func<string, string?> field) => new(
        field("Address") ?? "",
        field("Name") ?? "",
        field("Presentation") ?? RssSettings.Article,
        field("Articles") ?? "",
        field("Seconds") ?? "",
        On(field("Image")),
        On(field("Summary")),
        On(field("Date")),
        On(field("Source")),
        On(field("Qr")),
        field("Look") ?? RssSettings.Dark,
        On(field("Period")),
        field("From") ?? "",
        field("To") ?? "");

    private static bool On(string? value) => value is "on" or "true";
}
