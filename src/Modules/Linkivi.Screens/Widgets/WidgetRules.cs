using Linkivi.Feeds.Contracts;
using System.Text.Json;
using Linkivi.Playlists.Contracts;
using Linkivi.Screens.Player;

namespace Linkivi.Screens.Widgets;

/// <summary>Which widgets a screen gets, and how the player reads them (applications.md, rules 21 to 28; ecrans.md, rule 50).</summary>
internal static class WidgetRules
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>The widgets on for the screen whose kind the company keeps on; a place keeps one widget.</summary>
    public static IReadOnlyList<PlacedWidget> On(IEnumerable<PlacedWidget> placed, IReadOnlySet<WidgetKind> enabled, Guid screenId) =>
        placed.Where(w => w.ScreenId == screenId && w.On && enabled.Contains(w.Kind))
            .OrderBy(w => w.Kind)
            .DistinctBy(w => w.Place)
            .OrderBy(w => w.Place)
            .ToList();

    /// <summary>The widgets on for the scene whose kind the company keeps on (scenes.md, rule 9); a place keeps one widget.</summary>
    public static IReadOnlyList<PlacedWidget> OnScene(IEnumerable<PlacedWidget> placed, IReadOnlySet<WidgetKind> enabled, Guid sceneId) =>
        placed.Where(w => w.SceneId == sceneId && w.On && enabled.Contains(w.Kind))
            .OrderBy(w => w.Kind)
            .DistinctBy(w => w.Place)
            .OrderBy(w => w.Place)
            .ToList();

    /// <summary>A widget never added to the screen: its usual place, medium, dark (light for a message), default settings (rule 28).</summary>
    public static ScreenWidget Default(WidgetKind kind) => kind switch
    {
        WidgetKind.Clock => new(kind, false, WidgetPlace.BottomRight, WidgetSize.Medium, WidgetLook.Dark, new WidgetSettings()),
        WidgetKind.Ticker or WidgetKind.Rss => new(kind, false, WidgetPlace.BandBottom, WidgetSize.Medium, WidgetLook.Dark, new WidgetSettings()),
        WidgetKind.Weather => new(kind, false, WidgetPlace.BottomRight, WidgetSize.Medium, WidgetLook.Dark, new WidgetSettings()),
        WidgetKind.QrCode => new(kind, false, WidgetPlace.TopRight, WidgetSize.Medium, WidgetLook.Dark, new WidgetSettings()),
        WidgetKind.Countdown => new(kind, false, WidgetPlace.TopLeft, WidgetSize.Medium, WidgetLook.Dark, new WidgetSettings()),
        _ => new(kind, false, WidgetPlace.BottomLeft, WidgetSize.Medium, WidgetLook.Light, new WidgetSettings()),
    };

    /// <summary>The first place free for the kind, the wanted one first (rule 28); null when none is left.</summary>
    public static WidgetPlace? FirstFree(WidgetKind kind, WidgetPlace wanted, IReadOnlyCollection<WidgetPlace> taken) =>
        new[] { wanted, Default(kind).Place }.Concat(Enum.GetValues<WidgetPlace>())
            .Where(p => Fits(kind, p) && !taken.Contains(p)).Cast<WidgetPlace?>().FirstOrDefault();

    public static ScreenWidget View(PlacedWidget widget) => new(widget.Kind, widget.On, widget.Place, widget.Size, widget.Look, widget.Settings);

    public static PlayerWidget ToPlayer(PlacedWidget widget) => ToPlayer(widget.Kind, widget.Place, widget.Size, widget.Look, widget.Settings);

    public static PlayerWidget ToPlayer(WidgetKind kind, WidgetPlace place, WidgetSize size, WidgetLook look, WidgetSettings settings) =>
        new(Kind(kind), Place(place), Lower(size), Lower(look),
            kind == WidgetKind.Clock ? settings.Face : null,
            kind == WidgetKind.Clock ? settings.Date : null,
            kind != WidgetKind.Clock || settings.Hour24,
            kind is WidgetKind.Clock or WidgetKind.Rss or WidgetKind.Weather ? null : settings.Text,
            kind is WidgetKind.Ticker or WidgetKind.Rss or WidgetKind.Weather && settings.Label.Length > 0 ? settings.Label : null,
            kind is WidgetKind.Ticker or WidgetKind.Rss ? settings.Speed : null,
            kind is not (WidgetKind.Ticker or WidgetKind.Rss) && IsBand(place) ? settings.Align : null)
        {
            Feed = kind == WidgetKind.Rss ? FeedUrl(settings.Address) : null,
            Count = kind == WidgetKind.Rss ? settings.Count : null,
            Separator = kind == WidgetKind.Rss ? settings.Separator : null,
            Time = kind == WidgetKind.Rss ? settings.Time : null,
            Weather = kind == WidgetKind.Weather && settings.WeatherPlace is { } spot ? WeatherUrl(spot.Key) : null,
            Show = kind == WidgetKind.Weather ? settings.Show : null,
            MinMax = kind == WidgetKind.Weather ? settings.MinMax : null,
            Wind = kind == WidgetKind.Weather ? settings.Wind : null,
            Unit = kind == WidgetKind.Weather ? settings.Unit : null,
            Link = kind == WidgetKind.QrCode ? settings.Address : null,
            At = kind == WidgetKind.Countdown ? settings.At : null,
            Display = kind == WidgetKind.Countdown ? settings.Display : null,
            After = kind == WidgetKind.Countdown ? settings.After : null,
            Done = kind == WidgetKind.Countdown && settings.After == "text" ? settings.Done : null,
        };

    /// <summary>Where a screen asks for the weather of a place, by the key of its point (applications.md, rule 68; ADR 0030).</summary>
    public static string WeatherUrl(string key) => $"{PlayerEndpoints.Prefix}/weather/{key}";

    /// <summary>Where a screen asks for the articles of a feed, by the feed's key (ADR 0024).</summary>
    public static string FeedUrl(string address) => $"{PlayerEndpoints.Prefix}/feeds/{FeedAddress.KeyOf(address)}";

    /// <summary>What « Publier » copies to the screen: the player's widgets in JSON, or nothing without any.</summary>
    public static string Write(IReadOnlyList<PlacedWidget> widgets) =>
        widgets.Count == 0 ? "" : JsonSerializer.Serialize(widgets.Select(ToPlayer), Json);

    public static IReadOnlyList<PlayerWidget> Read(string published) =>
        published.Length == 0 ? [] : JsonSerializer.Deserialize<List<PlayerWidget>>(published, Json) ?? [];

    public static bool IsBand(WidgetPlace place) => place is WidgetPlace.BandTop or WidgetPlace.BandBottom;

    /// <summary>
    /// A ticker and a feed run in a band only (rules 26 and 58), a countdown and a QR code sit in a corner only (rule 79); the clock, the
    /// message and the weather go anywhere.
    /// </summary>
    public static bool Fits(WidgetKind kind, WidgetPlace place) => kind switch
    {
        WidgetKind.Ticker or WidgetKind.Rss => IsBand(place),
        WidgetKind.Countdown or WidgetKind.QrCode => !IsBand(place),
        _ => true,
    };

    /// <summary>
    /// The kinds the company keeps on that it may use: the feed only while the Flux RSS application is installed, the weather only while
    /// Météo is (rule 17 bis).
    /// </summary>
    public static HashSet<WidgetKind> Usable(IEnumerable<WidgetKind> enabled, IReadOnlySet<WidgetKind> offered) =>
        enabled.Where(offered.Contains).ToHashSet();

    /// <summary>The application each widget comes with, for those that come with one (rule 17 bis).</summary>
    public static string? ApplicationOf(WidgetKind kind) => kind switch
    {
        WidgetKind.Rss => IInstalledApplications.Rss,
        WidgetKind.Weather => IInstalledApplications.Weather,
        _ => null,
    };

    /// <summary>The kinds the company may see: those of no application, and those whose application is installed and on (rule 17 bis).</summary>
    public static async Task<IReadOnlySet<WidgetKind>> OfferedAsync(IInstalledApplications applications, CancellationToken cancellationToken)
    {
        var offered = new HashSet<WidgetKind>();
        foreach (var kind in Enum.GetValues<WidgetKind>())
        {
            if (ApplicationOf(kind) is not { } application || await applications.IsOnAsync(application, cancellationToken).ConfigureAwait(false))
            {
                offered.Add(kind);
            }
        }

        return offered;
    }

    public static string Kind(WidgetKind kind) => Lower(kind);

    /// <summary>« top-left », « band-bottom »…</summary>
    public static string Place(WidgetPlace place) => string.Concat(place.ToString().Select((c, i) => char.IsUpper(c) && i > 0 ? $"-{char.ToLowerInvariant(c)}" : $"{char.ToLowerInvariant(c)}"));

    private static string Lower<T>(T value)
        where T : struct, Enum => value.ToString().ToLowerInvariant();
}
