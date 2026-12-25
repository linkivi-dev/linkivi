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

        if (content.IsCanva || content.GooglePages is not null || content.IsGoogleSheets || content.IsGoogleDrive)
        {
            return [];
        }

        if (content.IsScene)
        {
            return content.Scene is { Parts: > 1 } scene ? [text["ScenePartsMany", scene.Parts]] : [];
        }

        if (content.Rss is { } rss)
        {
            return RssBadges.Of(rss, text);
        }

        if (content.Weather is { } weather)
        {
            return WeatherBadges.Of(weather, text);
        }

        if (content.HtmlPage is { } page)
        {
            return new[] { Transition(page.Transition, page.TransitionSpeed, text), Period(page.From, page.To, text) }.OfType<string>().ToList();
        }

        if (content.Slides is { } slides)
        {
            return Slideshow(content, slides, text);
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
            if (content.VideoLength > 0 && (start > 0 || end < content.VideoLength))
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

    private static List<string> Slideshow(ContentView content, SlideshowSettings slides, IStringLocalizer<PlaylistText> text)
    {
        var video = content.Application == Applications.VideoSlides;
        var badges = new List<string> { text[video ? "BadgeVideos" : "BadgeImages", slides.Media.Count].Value };
        if (!video && slides.Media.All(m => m.Duration is null))
        {
            badges.Add(text["BadgeEachImage", slides.SecondsPerImage]);
        }

        if (slides.Order == SlideshowSettings.Random)
        {
            badges.Add(text["BadgeRandom"]);
        }

        if (Transition(slides.TransitionFor(content.Application), slides.TransitionSpeed, text, video ? SlideshowSettings.NoTransition : SlideshowSettings.Fade) is { } transition)
        {
            badges.Add(transition);
        }

        if (slides.Motion != ContentSettings.NoMotion)
        {
            badges.Add(text[slides.Motion switch { ContentSettings.ZoomIn => "MotionZoomIn", ContentSettings.ZoomOut => "MotionZoomOut", _ => "MotionAlternate" }]);
        }

        if (slides.Fit == ContentSettings.Fill)
        {
            badges.Add(text["BadgeFill"]);
        }

        if (slides.Volume > 0)
        {
            badges.Add(text["BadgeSound", slides.Volume]);
        }

        if (Period(slides.From, slides.To, text) is { } period)
        {
            badges.Add(period);
        }

        if (slides.Media.Any(m => m.HasOwn || m.Plays > 1 || m.From is not null || m.To is not null))
        {
            badges.Add(text["BadgeOwnSettings"]);
        }

        return badges;
    }

    /// <summary>« Glisser », « Fondu · lent », or null for the <paramref name="usual"/> transition at its normal speed (rules 35 and 39 bis).</summary>
    public static string? Transition(string transition, string speed, IStringLocalizer<PlaylistText> text, string usual = SlideshowSettings.Fade)
    {
        var plain = transition == SlideshowSettings.NoTransition || speed == SlideshowSettings.NormalSpeed;
        if (plain && transition == usual)
        {
            return null;
        }

        var name = text[transition switch
        {
            SlideshowSettings.Slide => "TransitionSlide",
            SlideshowSettings.NoTransition => "TransitionNone",
            SlideshowSettings.FadeBlack => "TransitionFadeBlack",
            _ => "TransitionFade",
        }].Value;
        return plain ? name : text[speed == SlideshowSettings.Slow ? "BadgeTransitionSlow" : "BadgeTransitionFast", name].Value;
    }

    /// <summary>« 1.12.2026 – 31.12.2026 », « dès le 1.12.2026 », « jusqu'au 31.12.2026 », or null every day.</summary>
    public static string? Period(ContentSettings settings, IStringLocalizer<PlaylistText> text) => Period(settings.From, settings.To, text);

    public static string? Period(DateOnly? from, DateOnly? to, IStringLocalizer<PlaylistText> text) => (from, to) switch
    {
        ({ } start, { } end) => text["BadgePeriod", ContentForm.DateText(start), ContentForm.DateText(end)].Value,
        ({ } start, null) => text["BadgeFrom", ContentForm.DateText(start)].Value,
        (null, { } end) => text["BadgeUntil", ContentForm.DateText(end)].Value,
        _ => null,
    };
}
