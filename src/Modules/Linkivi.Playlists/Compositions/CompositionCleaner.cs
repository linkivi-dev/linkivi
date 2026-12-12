using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Linkivi.Media.Contracts;

namespace Linkivi.Playlists.Compositions;

/// <summary>
/// Reads a page sent by the browser and keeps only what Linkivi knows (compositions.md, rule 25; ADR 0022): known types,
/// fonts and colours, numbers within their bounds, texts cut to their length, media of the company's library only. Never throws
/// on a strange document: what cannot be read is dropped.
/// </summary>
public static partial class CompositionCleaner
{
    private const double MaxOffset = CompositionDocument.MaxSide * 2;

    /// <summary>The media ids the page names, to look up in the library before <see cref="Clean"/>.</summary>
    public static IReadOnlyList<Guid> MediaNamed(JsonNode? page)
    {
        var ids = new List<Guid>();
        if (page is not JsonObject root)
        {
            return ids;
        }

        Add(root["bgMedia"]);
        if (root["els"] is JsonArray els)
        {
            foreach (var el in els.OfType<JsonObject>())
            {
                Add(el["media"]);
            }
        }

        return ids.Distinct().ToList();

        void Add(JsonNode? node)
        {
            if (Id(node) is { } id)
            {
                ids.Add(id);
            }
        }
    }

    /// <summary>
    /// The page as kept: <paramref name="media"/> are the media of the library it may show, with their type; any other media
    /// is taken out of its element. Null when the page is not an object or weighs more than <see cref="CompositionDocument.MaxBytes"/>.
    /// </summary>
    public static CompositionDocument? Clean(JsonNode? page, IReadOnlyDictionary<Guid, MediaType> media)
    {
        if (page is not JsonObject root || page.ToJsonString().Length > CompositionDocument.MaxBytes)
        {
            return null;
        }

        var w = (int)Math.Round(Number(root["w"], CompositionDocument.MinSide, CompositionDocument.MaxSide, 1920));
        var h = (int)Math.Round(Number(root["h"], CompositionDocument.MinSide, CompositionDocument.MaxSide, 1080));
        var els = new List<CompositionElement>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (root["els"] is JsonArray array)
        {
            foreach (var node in array.OfType<JsonObject>())
            {
                if (els.Count == CompositionDocument.MaxElements)
                {
                    break;
                }

                if (Element(node, media, seen.Count) is { } el && seen.Add(el.Id))
                {
                    els.Add(el);
                }
            }
        }

        var background = Id(root["bgMedia"]);
        return new CompositionDocument
        {
            W = w,
            H = h,
            Bg = Colour(root["bg"]) ?? "#FFFFFF",
            BgMedia = background is { } b && media.TryGetValue(b, out var type) && type == MediaType.Image ? b : null,
            Guides = Bool(root["guides"]) ?? true,
            Els = els,
        };
    }

    private static CompositionElement? Element(JsonObject node, IReadOnlyDictionary<Guid, MediaType> media, int index)
    {
        var type = Text(node["type"], 10);
        if (type is null || !CompositionTypes.All.Contains(type))
        {
            return null;
        }

        var id = Text(node["id"], 40) is { } given && IdPattern().IsMatch(given) ? given : $"e{index + 1}";
        var el = new CompositionElement
        {
            Id = id,
            Type = type,
            X = Number(node["x"], -MaxOffset, MaxOffset, 0),
            Y = Number(node["y"], -MaxOffset, MaxOffset, 0),
            W = Number(node["w"], 1, MaxOffset, 100),
            H = Number(node["h"], 1, MaxOffset, 100),
            Rot = Number(node["rot"], -180, 180, 0),
            Opacity = Number(node["opacity"], 0, 1, 1),
            Locked = Bool(node["locked"]) ?? false,
            Hidden = Bool(node["hidden"]) ?? false,
        };
        return type switch
        {
            CompositionTypes.Text => el with
            {
                Text = Text(node["text"], CompositionTypes.TextMaxLength) ?? "",
                Font = OneOf(node["font"], CompositionTypes.Fonts, "plex"),
                Size = Number(node["size"], 8, 1000, 56),
                Weight = Number(node["weight"], 400, 700, 400) >= 600 ? 700 : 400,
                Italic = Bool(node["italic"]) ?? false,
                Align = OneOf(node["align"], ["left", "center", "right"], "left"),
                Spacing = OneOf(node["spacing"], ["tight", "normal", "wide"], "normal"),
                Color = Colour(node["color"]) ?? "#0B1F3A",
            },
            CompositionTypes.Shape => Shape(el, node),
            CompositionTypes.Image or CompositionTypes.Video => el with
            {
                Media = Id(node["media"]) is { } m && media.TryGetValue(m, out var kind)
                    && kind == (type == CompositionTypes.Video ? MediaType.Video : MediaType.Image) ? m : null,
                Fit = OneOf(node["fit"], ["fill", "whole"], "fill"),
                Radius = Number(node["radius"], 0, 50, 0),
                Start = type == CompositionTypes.Video ? Optional(node["start"], 0, ImportLimits.MaxVideoSeconds) : null,
                End = type == CompositionTypes.Video ? Optional(node["end"], 0, ImportLimits.MaxVideoSeconds) : null,
            },
            CompositionTypes.Rss => Feed(el, node),
            CompositionTypes.Weather => Weather(el, node),
            CompositionTypes.Countdown => Countdown(el, node),
            CompositionTypes.Qr => el with
            {
                Url = Text(node["url"], CompositionTypes.UrlMaxLength) ?? "",
                Color = Colour(node["color"]) ?? "#0B1F3A",
                Back = Colour(node["back"]) ?? "#FFFFFF",
            },
            _ => el with
            {
                Icon = Text(node["icon"], 40) is { } icon && IconPattern().IsMatch(icon) ? icon : "star",
                Color = Colour(node["color"]) ?? "#0B1F3A",
            },
        };
    }

    private static CompositionElement Shape(CompositionElement el, JsonObject node)
    {
        var kind = OneOf(node["kind"], CompositionTypes.Shapes, "rect");
        var stroked = kind is "frame" or "line" or "arrow";
        return el with
        {
            Kind = kind,
            Fill = Colour(node["fill"]) ?? "#2F6FAD",
            Stroke = stroked ? Number(node["stroke"], 1, 200, 8) : null,
            Radius = kind is "rect" or "frame" ? Number(node["radius"], 0, 50, 0) : null,
        };
    }

    /// <summary>A Flux RSS element (rule 11 ter): its address kept as typed, even wrong (shown « Flux à vérifier »), its settings within bounds.</summary>
    private static CompositionElement Feed(CompositionElement el, JsonObject node) => el with
    {
        Url = Text(node["url"], CompositionTypes.UrlMaxLength)?.Trim() ?? "",
        Pres = OneOf(node["pres"], CompositionTypes.Presentations, "list"),
        Count = (int)Math.Round(Number(node["count"], 1, CompositionTypes.MaxArticles, 5)),
        Seconds = (int)Math.Round(Number(node["seconds"], 1, CompositionTypes.MaxSecondsPerArticle, 10)),
        Speed = OneOf(node["speed"], ["slow", "normal", "fast"], "normal"),
        ShowImage = Bool(node["showImage"]) ?? true,
        ShowSummary = Bool(node["showSummary"]) ?? false,
        ShowDate = Bool(node["showDate"]) ?? true,
        ShowSource = Bool(node["showSource"]) ?? false,
        Font = OneOf(node["font"], CompositionTypes.Fonts, "plex"),
        Size = Number(node["size"], 8, 1000, 40),
        Align = OneOf(node["align"], ["left", "center", "right"], "left"),
        Color = Colour(node["color"]) ?? "#0B1F3A",
        Fill = Colour(node["fill"]),
    };

    /// <summary>
    /// A Météo element (rule 11 quater): its place, a name and a point on Earth, or none yet (the element then waits for one); its settings
    /// within bounds.
    /// </summary>
    private static CompositionElement Weather(CompositionElement el, JsonObject node)
    {
        var lat = Coordinate(node["lat"], 90);
        var lon = Coordinate(node["lon"], 180);
        var place = Text(node["text"], 80)?.Trim() ?? "";
        var located = lat is not null && lon is not null && place.Length > 0;
        return el with
        {
            Text = located ? place : "",
            Lat = located ? lat : null,
            Lon = located ? lon : null,
            Show = OneOf(node["show"], ["now", "days"], "now"),
            Unit = OneOf(node["unit"], ["c", "f"], "c"),
            MinMax = Bool(node["minMax"]) ?? true,
            Wind = Bool(node["wind"]) ?? false,
            Font = OneOf(node["font"], CompositionTypes.Fonts, "plex"),
            Size = Number(node["size"], 8, 1000, 48),
            Align = OneOf(node["align"], ["left", "center", "right"], "left"),
            Color = Colour(node["color"]) ?? "#0B1F3A",
            Fill = Colour(node["fill"]),
        };
    }

    /// <summary>A Compte à rebours element (rule 11 quinquies): a moment that is not one is forgotten (the element then shows an example).</summary>
    private static CompositionElement Countdown(CompositionElement el, JsonObject node) => el with
    {
        Text = Text(node["text"], 30)?.Trim() ?? "",
        At = Text(node["at"], 16) is { } at && DateTime.TryParseExact(at, "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _) ? at : "",
        Display = OneOf(node["display"], ["dhm", "days", "dhms"], "dhm"),
        After = OneOf(node["after"], ["hide", "text"], "hide"),
        Done = Text(node["done"], 40)?.Trim() ?? "",
        Font = OneOf(node["font"], CompositionTypes.Fonts, "plex"),
        Size = Number(node["size"], 8, 1000, 64),
        Align = OneOf(node["align"], ["left", "center", "right"], "left"),
        Color = Colour(node["color"]) ?? "#FFFFFF",
        Fill = Colour(node["fill"]),
    };

    /// <summary>A link a QR code may hold: an http or https address.</summary>
    public static bool IsLink(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private static double Number(JsonNode? node, double min, double max, double fallback)
    {
        var value = node is JsonValue v && v.TryGetValue<double>(out var d) && double.IsFinite(d) ? d
            : node is JsonValue s && s.TryGetValue<string>(out var text) && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) && double.IsFinite(parsed) ? parsed
            : fallback;
        return Math.Round(Math.Clamp(value, min, max), 2);
    }

    private static double? Optional(JsonNode? node, double min, double max) =>
        node is null || node.GetValueKind() == JsonValueKind.Null ? null : Number(node, min, max, min);

    /// <summary>A latitude or longitude, rounded like the weather points; null when missing or out of the globe, never moved to its edge.</summary>
    private static double? Coordinate(JsonNode? node, double limit) =>
        node is JsonValue v && v.TryGetValue<double>(out var d) && double.IsFinite(d) && Math.Abs(d) <= limit ? Math.Round(d, 2) : null;

    private static bool? Bool(JsonNode? node) => node is JsonValue v && v.TryGetValue<bool>(out var b) ? b : null;

    private static string? Text(JsonNode? node, int max) =>
        node is JsonValue v && v.TryGetValue<string>(out var text) ? text.Length > max ? text[..max] : text : null;

    private static string OneOf(JsonNode? node, IEnumerable<string> allowed, string fallback) =>
        Text(node, 20) is { } value && allowed.Contains(value) ? value : fallback;

    private static string? Colour(JsonNode? node) =>
        Text(node, 7) is { } value && ColourPattern().IsMatch(value) ? value.ToUpperInvariant() : null;

    private static Guid? Id(JsonNode? node) => Text(node, 40) is { } text && Guid.TryParse(text, out var id) ? id : null;

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex ColourPattern();

    [GeneratedRegex("^[A-Za-z0-9_-]{1,40}$")]
    private static partial Regex IdPattern();

    [GeneratedRegex("^[a-z0-9-]{1,40}$")]
    private static partial Regex IconPattern();
}
