using System.Text.Json;
using Linkivi.Screens.Player;

namespace Linkivi.Screens.Widgets;

/// <summary>Which widgets a screen gets, and how the player reads them (applications.md, rules 21 and 22; ecrans.md, rule 50).</summary>
internal static class WidgetRules
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>The widgets on, aimed at the screen's zone and not cut on it; the oldest keeps a place two of them aim at.</summary>
    public static IReadOnlyList<Widget> On(IEnumerable<Widget> widgets, IEnumerable<WidgetCut> cuts, Guid screenId, Guid zoneId)
    {
        var cut = cuts.Where(c => c.ScreenId == screenId).Select(c => c.WidgetId).ToHashSet();
        return widgets.Where(w => w.On && w.Aims(zoneId) && !cut.Contains(w.Id))
            .OrderBy(w => w.CreatedAt).ThenBy(w => w.Id)
            .DistinctBy(w => w.Place)
            .OrderBy(w => w.Place)
            .ToList();
    }

    public static PlayerWidget ToPlayer(Widget widget) =>
        new(Kind(widget.Kind), Place(widget.Place), Lower(widget.Size), Lower(widget.Look),
            widget.Kind == WidgetKind.Clock ? widget.Settings.Face : null,
            widget.Kind == WidgetKind.Clock ? widget.Settings.Date : null,
            widget.Kind != WidgetKind.Clock || widget.Settings.Hour24,
            widget.Kind == WidgetKind.Clock ? null : widget.Settings.Text,
            widget.Kind == WidgetKind.Ticker && widget.Settings.Label.Length > 0 ? widget.Settings.Label : null,
            widget.Kind == WidgetKind.Ticker ? widget.Settings.Speed : null);

    /// <summary>What « Publier » copies to the screen: the player's widgets in JSON, or nothing without any.</summary>
    public static string Write(IReadOnlyList<Widget> widgets) =>
        widgets.Count == 0 ? "" : JsonSerializer.Serialize(widgets.Select(ToPlayer), Json);

    public static IReadOnlyList<PlayerWidget> Read(string published) =>
        published.Length == 0 ? [] : JsonSerializer.Deserialize<List<PlayerWidget>>(published, Json) ?? [];

    public static bool IsBand(WidgetPlace place) => place is WidgetPlace.BandTop or WidgetPlace.BandBottom;

    /// <summary>A ticker runs in a band only (rule 26); the clock and the message go anywhere.</summary>
    public static bool Fits(WidgetKind kind, WidgetPlace place) => kind != WidgetKind.Ticker || IsBand(place);

    public static string Kind(WidgetKind kind) => Lower(kind);

    /// <summary>« top-left », « band-bottom »…</summary>
    public static string Place(WidgetPlace place) => string.Concat(place.ToString().Select((c, i) => char.IsUpper(c) && i > 0 ? $"-{char.ToLowerInvariant(c)}" : $"{char.ToLowerInvariant(c)}"));

    private static string Lower<T>(T value)
        where T : struct, Enum => value.ToString().ToLowerInvariant();
}
