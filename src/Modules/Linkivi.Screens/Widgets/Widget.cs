using Linkivi.Modularity;

namespace Linkivi.Screens.Widgets;

/// <summary>The widgets that exist (applications.md, rules 25 to 27); weather, logo and QR code come next.</summary>
public enum WidgetKind
{
    Clock,
    Ticker,
    Message,
}

/// <summary>A corner, over what is shown, or a band that takes its own room (rule 22).</summary>
public enum WidgetPlace
{
    TopLeft,
    TopRight,
    BottomLeft,
    BottomRight,
    BandTop,
    BandBottom,
}

public enum WidgetSize
{
    Small,
    Medium,
    Large,
}

/// <summary>Dark or light see-through background, or the Night colour of the charte (rule 23).</summary>
public enum WidgetLook
{
    Dark,
    Light,
    Color,
}

/// <summary>
/// A widget of the company (applications.md, rules 20 to 24): set once, shown on every screen or on the screens of chosen zones,
/// unless it is off or cut on a screen. What the screens show changes with « Publier » (ecrans.md, rule 50).
/// </summary>
internal sealed class Widget : IOrganizationOwned
{
    public const int NameMaxLength = 60;

    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public WidgetKind Kind { get; set; }

    public required string Name { get; set; }

    public WidgetPlace Place { get; set; }

    public WidgetSize Size { get; set; } = WidgetSize.Medium;

    public WidgetLook Look { get; set; }

    /// <summary>Off, it leaves every screen without being lost (rule 29).</summary>
    public bool On { get; set; } = true;

    /// <summary>Every screen, those added later included; otherwise the screens of <see cref="ZoneIds"/> (rule 21).</summary>
    public bool AllScreens { get; set; } = true;

    public List<Guid> ZoneIds { get; set; } = [];

    public WidgetSettings Settings { get; set; } = new();

    /// <summary>The oldest wins a place two widgets aim at on one screen (rule 22).</summary>
    public DateTimeOffset CreatedAt { get; set; }

    public uint Version { get; set; }

    public bool Aims(Guid zoneId) => AllScreens || ZoneIds.Contains(zoneId);
}

/// <summary>A widget switched off on one screen only, in the window of that screen (ecrans.md, rule 49).</summary>
internal sealed class WidgetCut : IOrganizationOwned
{
    public Guid WidgetId { get; set; }

    public Guid ScreenId { get; set; }

    public Guid OrganizationId { get; set; }
}

/// <summary>
/// What a widget of each kind is set to, kept as JSON (rules 25 to 27): the clock's <paramref name="Face"/> (« digital », « analog »),
/// <paramref name="Date"/> (« none », « short », « long ») and <paramref name="Hour24"/>; the text of a ticker or a message, the ticker's
/// <paramref name="Label"/> and <paramref name="Speed"/> (« slow », « normal », « fast »).
/// </summary>
public sealed record WidgetSettings(
    string Face = "digital", string Date = "short", bool Hour24 = true, string Text = "", string Label = "", string Speed = "normal")
{
    public const int TickerMaxLength = 500;

    public const int MessageMaxLength = 80;

    public const int LabelMaxLength = 20;

    public static readonly string[] Faces = ["digital", "analog"];

    public static readonly string[] Dates = ["none", "short", "long"];

    public static readonly string[] Speeds = ["slow", "normal", "fast"];
}
