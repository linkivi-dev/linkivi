using Linkivi.Screens.Widgets;

namespace Linkivi.Screens.Pages.Widgets;

/// <summary>A base widget (applications.md, rule 20): its text key, icon and colour; without <paramref name="Kind"/>, it is « Bientôt ».</summary>
public sealed record WidgetTile(string Key, string Icon, string Color, WidgetKind? Kind);

/// <summary>The base widgets, in the order of the mockup: those that exist can be added, the others come later.</summary>
internal static class WidgetCatalogue
{
    public static readonly IReadOnlyList<WidgetTile> Tiles =
    [
        new("Clock", "clock", "#0B1F3A", WidgetKind.Clock),
        new("Weather", "cloud-sun", "#3D63F2", null),
        new("Ticker", "ticker", "#4F6BED", WidgetKind.Ticker),
        new("Logo", "badge", "#E58A00", null),
        new("QrCode", "qr", "#5A6B80", null),
        new("Message", "message", "#1F8A5B", WidgetKind.Message),
        new("News", "rss", "#C2410C", null),
        new("Countdown", "timer", "#7C3AED", null),
    ];

    public static WidgetTile Of(WidgetKind kind) => Tiles.First(t => t.Kind == kind);
}
