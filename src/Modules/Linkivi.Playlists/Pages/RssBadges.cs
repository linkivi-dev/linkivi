using Microsoft.Extensions.Localization;

namespace Linkivi.Playlists.Pages;

/// <summary>The words under the name of a Flux RSS content (applications.md, rule 55): articles, presentation, pace, QR code, look, period.</summary>
internal static class RssBadges
{
    public static IReadOnlyList<string> Of(RssSettings rss, IStringLocalizer<PlaylistText> text)
    {
        var badges = new List<string>
        {
            text[rss.Articles == 1 ? "BadgeOneArticle" : "BadgeArticles", rss.Articles].Value,
            text[Presentation(rss.Presentation)].Value,
            text["BadgeEachArticle", rss.SecondsPerArticle].Value,
        };
        if (rss.Qr)
        {
            badges.Add(text["BadgeQr"]);
        }

        if (rss.Look != RssSettings.Dark)
        {
            badges.Add(text[rss.Look == RssSettings.Light ? "LookLight" : "LookColor"]);
        }

        if (ContentBadges.Period(rss.From, rss.To, text) is { } period)
        {
            badges.Add(period);
        }

        return badges;
    }

    public static string Presentation(string presentation) => presentation switch
    {
        RssSettings.List => "RssList",
        RssSettings.Cover => "RssCover",
        _ => "RssArticle",
    };
}
