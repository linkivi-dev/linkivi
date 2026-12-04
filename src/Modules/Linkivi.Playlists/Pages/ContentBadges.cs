using Microsoft.Extensions.Localization;

namespace Linkivi.Playlists.Pages;

/// <summary>What is not set by default on a content, in a few words under its name in the list (applications.md, rule 12).</summary>
internal static class ContentBadges
{
    public static IReadOnlyList<string> Of(ContentView content, IStringLocalizer<PlaylistText> text)
    {
        if (content.IsComposition)
        {
            return content.AlsoIn.Count == 0 ? [] : [text["AlsoIn", string.Join(", ", content.AlsoIn)]];
        }

        var settings = content.Settings;
        var badges = new List<string>();
        var background = settings.BackgroundFor(content.Application);
        if (settings.Fit == ContentSettings.Fill)
        {
            badges.Add(text["BadgeFill"]);
        }
        else if (background != (content.IsVideo ? ContentSettings.Black : ContentSettings.Blur))
        {
            badges.Add(text[background switch { ContentSettings.Black => "BadgeBlack", ContentSettings.Blur => "BadgeBlur", _ => "BadgeColor" }]);
        }

        if (settings.Motion != ContentSettings.NoMotion)
        {
            badges.Add(text[settings.Motion == ContentSettings.ZoomIn ? "MotionZoomIn" : "MotionZoomOut"]);
        }

        if (content.IsVideo)
        {
            var (start, end) = settings.ExtractOf(content.VideoLength);
            if (start > 0 || end < content.VideoLength)
            {
                badges.Add(text["BadgeExtract", Durations.Clock(start), Durations.Clock(end)]);
            }

            if (settings.Plays > 1)
            {
                badges.Add(text["BadgePlays", settings.Plays]);
            }

            if (settings.Volume > 0)
            {
                badges.Add(text["BadgeSound", settings.Volume]);
            }
        }

        if (Period(settings, text) is { } period)
        {
            badges.Add(period);
        }

        return badges;
    }

    /// <summary>« 1.12.2026 – 31.12.2026 », « dès le 1.12.2026 », « jusqu'au 31.12.2026 », or null every day.</summary>
    public static string? Period(ContentSettings settings, IStringLocalizer<PlaylistText> text) => (settings.From, settings.To) switch
    {
        ({ } from, { } to) => text["BadgePeriod", ContentForm.DateText(from), ContentForm.DateText(to)].Value,
        ({ } from, null) => text["BadgeFrom", ContentForm.DateText(from)].Value,
        (null, { } to) => text["BadgeUntil", ContentForm.DateText(to)].Value,
        _ => null,
    };
}
