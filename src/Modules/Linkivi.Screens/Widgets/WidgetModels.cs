using Linkivi.Organizations.Contracts;
using Linkivi.Screens.Player;

namespace Linkivi.Screens.Widgets;

public enum WidgetOutcome
{
    Done,
    NotFound,
    Changed,
    NameMissing,
    NameTooLong,
    TextMissing,
    TextTooLong,
    LabelTooLong,
    PlaceRefused,
    PlaceTaken,
    ZonesMissing,
}

/// <summary>What the window of a widget posts.</summary>
public sealed record WidgetForm(
    WidgetKind Kind, string Name, WidgetPlace Place, WidgetSize Size, WidgetLook Look, bool AllScreens, IReadOnlyList<Guid> ZoneIds, WidgetSettings Settings);

/// <summary>A line of Réglages > Widgets (rule 29), with the names of its zones and its number of screens.</summary>
public sealed record WidgetRow(
    Guid Id, WidgetKind Kind, string Name, WidgetSettings Settings, WidgetPlace Place, bool On, bool AllScreens, IReadOnlyList<string> Zones, int Screens);

public sealed record WidgetListing(IReadOnlyList<WidgetRow> Rows, int ScreenCount, bool CanManage);

/// <summary>A screen the window can preview on: its picture and the other widgets it shows (rule 28).</summary>
public sealed record WidgetScreen(
    Guid Id, string Name, Guid ZoneId, bool Portrait, Guid? PreviewMediaId, string? PlaylistName, IReadOnlyList<PlayerWidget> Others);

/// <summary>Another widget that is on: the place it takes, everywhere or in its zones (rule 22).</summary>
public sealed record WidgetTaker(string Name, WidgetPlace Place, bool AllScreens, IReadOnlyList<Guid> ZoneIds);

public sealed record WidgetWindow(WidgetView? Widget, IReadOnlyList<ZoneSummary> Zones, IReadOnlyList<WidgetScreen> Screens, IReadOnlyList<WidgetTaker> Takers);

/// <summary>A widget in the window of a screen (ecrans.md, rule 49): <paramref name="Kept"/> is false when it is cut on this screen.</summary>
public sealed record ScreenWidget(
    Guid Id, WidgetKind Kind, string Name, WidgetPlace Place, bool AllScreens, IReadOnlyList<string> Zones, bool Kept, PlayerWidget Look);

/// <summary>A widget as its window shows it.</summary>
public sealed record WidgetView(
    Guid Id, WidgetKind Kind, string Name, WidgetPlace Place, WidgetSize Size, WidgetLook Look, bool AllScreens, IReadOnlyList<Guid> ZoneIds,
    WidgetSettings Settings, uint Version);

/// <summary>The rules a widget is checked against before it is kept (applications.md, rules 22 to 27).</summary>
internal static class WidgetChecks
{
    public static WidgetOutcome? Check(WidgetKind kind, WidgetForm form, IReadOnlyList<Guid> zones)
    {
        var name = form.Name.Trim();
        var text = form.Settings.Text.Trim();
        return name.Length == 0 ? WidgetOutcome.NameMissing
            : name.Length > Widget.NameMaxLength ? WidgetOutcome.NameTooLong
            : kind != WidgetKind.Clock && text.Length == 0 ? WidgetOutcome.TextMissing
            : kind == WidgetKind.Ticker && text.Length > WidgetSettings.TickerMaxLength ? WidgetOutcome.TextTooLong
            : kind == WidgetKind.Message && text.Length > WidgetSettings.MessageMaxLength ? WidgetOutcome.TextTooLong
            : kind == WidgetKind.Ticker && form.Settings.Label.Trim().Length > WidgetSettings.LabelMaxLength ? WidgetOutcome.LabelTooLong
            : !Enum.IsDefined(form.Place) || !WidgetRules.Fits(kind, form.Place) ? WidgetOutcome.PlaceRefused
            : !form.AllScreens && zones.Count == 0 ? WidgetOutcome.ZonesMissing
            : null;
    }

    /// <summary>Only what the kind uses, trimmed; an unknown choice falls back to the default.</summary>
    public static WidgetSettings Kept(WidgetKind kind, WidgetSettings posted)
    {
        var standard = new WidgetSettings();
        return kind switch
        {
            WidgetKind.Clock => standard with
            {
                Face = WidgetSettings.Faces.Contains(posted.Face) ? posted.Face : standard.Face,
                Date = WidgetSettings.Dates.Contains(posted.Date) ? posted.Date : standard.Date,
                Hour24 = posted.Hour24,
            },
            WidgetKind.Ticker => standard with
            {
                Text = Lines(posted.Text),
                Label = posted.Label.Trim(),
                Speed = WidgetSettings.Speeds.Contains(posted.Speed) ? posted.Speed : standard.Speed,
            },
            _ => standard with { Text = posted.Text.Trim() },
        };
    }

    /// <summary>Two widgets clash when they take the same place on at least one zone (rule 22).</summary>
    public static bool Clash(WidgetTaker one, WidgetTaker other) =>
        one.Place == other.Place && (one.AllScreens || other.AllScreens || one.ZoneIds.Intersect(other.ZoneIds).Any());

    private static string Lines(string text) => string.Join('\n', text.Trim().Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').Select(l => l.Trim()));
}

/// <summary>The switches of the window of a screen (ecrans.md, rule 49): the widgets it showed and those left on.</summary>
public sealed record ScreenWidgetSwitches(IReadOnlyCollection<Guid> Shown, IReadOnlySet<Guid> Kept);
