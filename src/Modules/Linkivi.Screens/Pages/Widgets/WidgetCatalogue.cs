using Linkivi.Screens.Player;
using Linkivi.Screens.Widgets;

namespace Linkivi.Screens.Pages.Widgets;

/// <summary>
/// A base widget (applications.md, rule 20): its text key, icon, colour and rubric of the Store; without <paramref name="Kind"/>, it is
/// « Bientôt ». <paramref name="Sample"/> is how its card shows it on a screen (kind, place, size, look); its text comes from « Sample » + key.
/// </summary>
public sealed record WidgetTile(string Key, string Icon, string Color, WidgetKind? Kind, PlayerWidget Sample)
{
    /// <summary>Short marks of the card: (icon, text key).</summary>
    public IReadOnlyList<(string Icon, string Text)> Hints { get; init; } = [];
}

/// <summary>A rubric of the widgets' Store: its title key, its icon and its widgets.</summary>
public sealed record WidgetGroup(string Title, string Icon, IReadOnlyList<WidgetTile> Tiles);

/// <summary>The base widgets, by rubric: those that exist can be added, the others come later.</summary>
internal static class WidgetCatalogue
{
    private static readonly (string, string) Offline = ("wifi-off", "HintOffline");
    private static readonly (string, string) CornerOrBand = ("landscape", "HintCornerOrBand");
    private static readonly (string, string) Band = ("ticker", "HintBand");
    private static readonly (string, string) Corner = ("landscape", "HintCorner");
    private static readonly (string, string) Hourly = ("rotate-cw", "HintHourly");

    public static readonly IReadOnlyList<WidgetGroup> Groups =
    [
        new("GroupTime", "clock",
        [
            new("Clock", "clock", "#0B1F3A", WidgetKind.Clock, new("clock", "bottom-right", "large", "dark", "digital", "short")) { Hints = [Offline, CornerOrBand] },
            new("Countdown", "timer", "#7C3AED", null, new("message", "bottom-right", "large", "color")) { Hints = [Offline, Corner] },
        ]),
        new("GroupText", "message",
        [
            new("Ticker", "ticker", "#4F6BED", WidgetKind.Ticker, new("ticker", "band-bottom", "medium", "dark", Label: "")) { Hints = [Offline, Band] },
            new("Message", "message", "#1F8A5B", WidgetKind.Message, new("message", "bottom-left", "large", "light")) { Hints = [Offline, CornerOrBand] },
        ]),
        new("GroupInfo", "cloud-sun",
        [
            new("Weather", "cloud-sun", "#3D63F2", null, new("message", "bottom-right", "large", "dark")) { Hints = [Hourly, Corner] },
            new("News", "rss", "#C2410C", null, new("ticker", "band-bottom", "medium", "color", Label: "")) { Hints = [Hourly, Band] },
        ]),
        new("GroupBrand", "badge",
        [
            new("Logo", "badge", "#E58A00", null, new("message", "top-left", "large", "light")) { Hints = [Offline, Corner] },
            new("QrCode", "qr", "#5A6B80", null, new("qr", "bottom-right", "large", "light")) { Hints = [Offline, Corner] },
        ]),
    ];

    public static IEnumerable<WidgetTile> Tiles => Groups.SelectMany(g => g.Tiles);

    public static WidgetTile Of(WidgetKind kind) => Tiles.First(t => t.Kind == kind);
}
