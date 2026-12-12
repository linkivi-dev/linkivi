using Linkivi.Screens.Widgets;

namespace Linkivi.Screens.Pages.Widgets;

/// <summary>A base widget (applications.md, rules 20 and 78): its text key, icon and colour.</summary>
public sealed record WidgetTile(string Key, string Icon, string Color, WidgetKind Kind);

/// <summary>The base widgets, in the order of Réglages > Widgets and of the window of a screen (rule 83).</summary>
internal static class WidgetCatalogue
{
    public static readonly IReadOnlyList<WidgetTile> Tiles =
    [
        new("Clock", "clock", "#0B1F3A", WidgetKind.Clock),
        new("Ticker", "ticker", "#4F6BED", WidgetKind.Ticker),
        new("Message", "message", "#1F8A5B", WidgetKind.Message),
        new("Countdown", "timer", "#7C3AED", WidgetKind.Countdown),
        new("QrCode", "qr", "#5A6B80", WidgetKind.QrCode),
        new("Weather", "cloud-sun", "#3D63F2", WidgetKind.Weather),
        new("Rss", "rss", "#F2541B", WidgetKind.Rss),
    ];

    public static WidgetTile Of(WidgetKind kind) => Tiles.First(t => t.Kind == kind);
}
