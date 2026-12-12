using Linkivi.Modularity;

namespace Linkivi.Screens.Widgets;

/// <summary>The widgets that exist (applications.md, rules 25 to 27 and 78 to 83), in the order of the lists (rule 83).</summary>
public enum WidgetKind
{
    Clock,
    Ticker,
    Message,

    /// <summary>The days, hours and minutes before a date, at the company's time (rules 81 and 82), in a corner only.</summary>
    Countdown,

    /// <summary>A QR code that opens a link, with a short text under it (rule 80), in a corner only.</summary>
    QrCode,

    /// <summary>The weather of a place (rules 61 to 70), offered only while the Météo application is installed (rule 17 bis).</summary>
    Weather,

    /// <summary>The titles of a feed in a band (rules 58 to 60), offered only while the Flux RSS application is installed (rule 17 bis).</summary>
    Rss,
}

/// <summary>A corner, over what is shown, or a band that takes its own room (rule 23).</summary>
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

/// <summary>Dark or light see-through background, or the Night colour of the charte (rule 24).</summary>
public enum WidgetLook
{
    Dark,
    Light,
    Color,
}

/// <summary>A sort of widget the company turned on: it is offered in the window of every screen (applications.md, rules 19 and 21).</summary>
internal sealed class EnabledWidget : IOrganizationOwned
{
    public Guid OrganizationId { get; set; }

    public WidgetKind Kind { get; set; }
}

/// <summary>
/// A widget on one screen, with its own settings (applications.md, rules 23 to 28; ecrans.md, rule 49): at most one of each kind per
/// screen. Off, it leaves the screen and keeps its settings. What the screen shows changes with « Publier » (ecrans.md, rule 50).
/// </summary>
internal sealed class PlacedWidget : IOrganizationOwned
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    /// <summary>The screen it is on, or null for a widget of a scene (scenes.md, rule 9; ADR 0027).</summary>
    public Guid? ScreenId { get; set; }

    /// <summary>The scene it is on, or null for a widget of a screen.</summary>
    public Guid? SceneId { get; set; }

    public WidgetKind Kind { get; set; }

    public bool On { get; set; } = true;

    public WidgetPlace Place { get; set; }

    public WidgetSize Size { get; set; } = WidgetSize.Medium;

    public WidgetLook Look { get; set; }

    public WidgetSettings Settings { get; set; } = new();
}

/// <summary>
/// What a widget of each kind is set to, kept as JSON (rules 25 to 27): the clock's <paramref name="Face"/> (« digital », « analog »),
/// <paramref name="Date"/> (« none », « short », « long ») and <paramref name="Hour24"/>; the text of a ticker or a message, the ticker's
/// <paramref name="Label"/> and <paramref name="Speed"/> (« slow », « normal », « fast »); in a band, the clock's or the message's
/// <paramref name="Align"/> (« left », « center », « right »); the feed's <paramref name="Address"/>, the <paramref name="Count"/> of titles,
/// their <paramref name="Separator"/> (« dot », « dash », « bar ») and whether each shows its <paramref name="Time"/> (rule 59). The weather's
/// place (<paramref name="Location"/>, <paramref name="Region"/>, <paramref name="Latitude"/>, <paramref name="Longitude"/>), its name on the
/// screen in <paramref name="Label"/>, what it <paramref name="Show"/>s (« now », « days »), the day's <paramref name="MinMax"/>, the
/// <paramref name="Wind"/> and the <paramref name="Unit"/> (« c » for °C and km/h, « f » for °F and mph) (rule 66). The QR code's link in
/// <paramref name="Address"/> and the text under it in <paramref name="Text"/> (rule 80). The countdown's title in <paramref name="Text"/>,
/// the moment <paramref name="At"/> (« 2027-03-01T09:00 », at the company's time), its <paramref name="Display"/> (« dhm », « days »,
/// « dhms »), what it does <paramref name="After"/> the date (« hide », « text ») and that text, <paramref name="Done"/> (rule 81).
/// </summary>
public sealed record WidgetSettings(
    string Face = "digital", string Date = "short", bool Hour24 = true, string Text = "", string Label = "", string Speed = "normal",
    string Align = "left", string Address = "", int Count = 10, string Separator = "dot", bool Time = false,
    string Location = "", string Region = "", double? Latitude = null, double? Longitude = null, string Show = "now", bool MinMax = true,
    bool Wind = false, string Unit = "c", string At = "", string Display = "dhm", string After = "hide", string Done = "")
{
    public static readonly string[] Displays = ["dhm", "days", "dhms"];

    public static readonly string[] Afters = ["hide", "text"];

    public const int QrTextMaxLength = 30;

    public const int TitleMaxLength = 30;

    public const int DoneMaxLength = 40;

    public const int LinkMaxLength = 500;

    /// <summary>The countdown's moment as it is written (« 2027-03-01T09:00 »), when it is a real date and time.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public DateTime? Moment =>
        DateTime.TryParseExact(At, "yyyy-MM-dd'T'HH:mm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var moment)
            ? moment : null;

    /// <summary>A link a QR code may hold: an http or https address of 500 characters at most (rule 80).</summary>
    public static bool IsLink(string link) =>
        link.Length <= LinkMaxLength && Uri.TryCreate(link, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    public static readonly string[] Shows = ["now", "days"];

    public static readonly string[] Units = ["c", "f"];

    /// <summary>The place of a weather widget, when it has one that can be read.</summary>
    public Linkivi.Weather.Contracts.WeatherPlace? WeatherPlace =>
        Latitude is { } latitude && Longitude is { } longitude && new Linkivi.Weather.Contracts.WeatherPlace(Location, Region, latitude, longitude) is { IsUsable: true } place
            ? place : null;

    public const int MaxTitles = 20;

    public static readonly string[] Separators = ["dot", "dash", "bar"];

    public const int TickerMaxLength = 500;

    public const int MessageMaxLength = 80;

    public const int LabelMaxLength = 20;

    public static readonly string[] Faces = ["digital", "analog"];

    public static readonly string[] Dates = ["none", "short", "long"];

    public static readonly string[] Speeds = ["slow", "normal", "fast"];

    public static readonly string[] Aligns = ["left", "center", "right"];
}
