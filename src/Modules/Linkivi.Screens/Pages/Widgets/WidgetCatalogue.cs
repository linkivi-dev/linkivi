using Linkivi.Screens.Widgets;

namespace Linkivi.Screens.Pages.Widgets;

/// <summary>A base widget (applications.md, rule 20): its text key, icon and colour; without <paramref name="Kind"/>, it is « Bientôt ».</summary>
public sealed record WidgetTile(string Key, string Icon, string Color, WidgetKind? Kind);

/// <summary>The base widgets, those that exist first, in the order of Réglages > Widgets (rule 19).</summary>
internal static class WidgetCatalogue
{
    public static readonly IReadOnlyList<WidgetTile> Tiles =
    [
        new("Clock", "clock", "#0B1F3A", WidgetKind.Clock),
        new("Ticker", "ticker", "#4F6BED", WidgetKind.Ticker),
        new("Message", "message", "#1F8A5B", WidgetKind.Message),
        new("Weather", "cloud-sun", "#3D63F2", WidgetKind.Weather),
        new("Rss", "rss", "#F2541B", WidgetKind.Rss),
        new("Countdown", "timer", "#7C3AED", null),
        new("Logo", "badge", "#E58A00", null),
        new("QrCode", "qr", "#5A6B80", null),
    ];

    public static WidgetTile Of(WidgetKind kind) => Tiles.First(t => t.Kind == kind);
}
