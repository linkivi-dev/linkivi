namespace Linkivi.Playlists.Compositions;

/// <summary>
/// The page of a composition (compositions.md; ADR 0022): its size in pixels, its background (a colour, and an image that
/// fills it), whether the alignment guides are on, and its elements from the back to the front.
/// </summary>
public sealed record CompositionDocument
{
    public const int Version = 1;
    public const int MinSide = 320;
    public const int MaxSide = 7680;
    public const int MaxElements = 200;
    public const int MaxBytes = 256 * 1024;

    public int V { get; init; } = Version;

    public int W { get; init; } = 1920;

    public int H { get; init; } = 1080;

    public string Bg { get; init; } = "#FFFFFF";

    public Guid? BgMedia { get; init; }

    public bool Guides { get; init; } = true;

    public IReadOnlyList<CompositionElement> Els { get; init; } = [];

    public static CompositionDocument Blank(bool portrait) => portrait ? new() { W = 1080, H = 1920 } : new();

    /// <summary>The media the page shows: its background and the images and videos of its elements.</summary>
    public IEnumerable<Guid> Media() =>
        new[] { BgMedia }.Concat(Els.Select(e => e.Media)).OfType<Guid>().Distinct();

    /// <summary>
    /// The page without the elements of the applications that leave the screens: Flux RSS while it is off, Météo while it is not installed or
    /// off (applications.md, rules 57 and 63). An element's type is the name of its application.
    /// </summary>
    public CompositionDocument Without(IReadOnlySet<string> leaving) =>
        leaving.Count == 0 ? this : this with { Els = Els.Where(e => !leaving.Contains(e.Type)).ToList() };

    /// <summary>The page with <paramref name="replaced"/> shown as <paramref name="replacement"/> (medias.md, rule 14).</summary>
    public CompositionDocument Replace(Guid replaced, Guid replacement) => this with
    {
        BgMedia = BgMedia == replaced ? replacement : BgMedia,
        Els = Els.Select(e => e.Media == replaced ? e with { Media = replacement } : e).ToList(),
    };
}

/// <summary>
/// An element of a page: <see cref="Type"/> is one of <see cref="CompositionTypes"/>; its box in pixels of the page, turned by
/// <see cref="Rot"/> degrees; the other settings belong to its type and are null for the others.
/// </summary>
public sealed record CompositionElement
{
    public required string Id { get; init; }

    public required string Type { get; init; }

    public double X { get; init; }

    public double Y { get; init; }

    public double W { get; init; }

    public double H { get; init; }

    public double Rot { get; init; }

    /// <summary>0 to 1.</summary>
    public double Opacity { get; init; } = 1;

    public bool Locked { get; init; }

    public bool Hidden { get; init; }

    /// <summary>Text: what it says, on several lines.</summary>
    public string? Text { get; init; }

    /// <summary>Text: one of <see cref="CompositionTypes.Fonts"/>.</summary>
    public string? Font { get; init; }

    public double? Size { get; init; }

    /// <summary>Text: 400 or 700.</summary>
    public int? Weight { get; init; }

    public bool? Italic { get; init; }

    /// <summary>Text: « left », « center » or « right ».</summary>
    public string? Align { get; init; }

    /// <summary>Text: « tight », « normal » or « wide ».</summary>
    public string? Spacing { get; init; }

    /// <summary>Text and icon: « #RRGGBB ».</summary>
    public string? Color { get; init; }

    /// <summary>Shape: one of <see cref="CompositionTypes.Shapes"/>.</summary>
    public string? Kind { get; init; }

    public string? Fill { get; init; }

    /// <summary>Shape: the width of a frame's border, a line or an arrow, in pixels.</summary>
    public double? Stroke { get; init; }

    /// <summary>Rectangle, image and video: the rounding of the corners, in percent of the shorter side (0 to 50).</summary>
    public double? Radius { get; init; }

    /// <summary>Image, video: the media of the library.</summary>
    public Guid? Media { get; init; }

    /// <summary>Image, video: « fill » or « whole ».</summary>
    public string? Fit { get; init; }

    /// <summary>Video: the extract, in seconds; null for its start and its end.</summary>
    public double? Start { get; init; }

    public double? End { get; init; }

    /// <summary>QR code: the address it opens.</summary>
    public string? Url { get; init; }

    /// <summary>QR code: its background.</summary>
    public string? Back { get; init; }

    /// <summary>Icon: the name of a Linkivi icon.</summary>
    public string? Icon { get; init; }

    /// <summary>Flux RSS (rule 11 ter): « list », « article » or « ticker ». Its address is <see cref="Url"/>, its background <see cref="Fill"/> (null: transparent).</summary>
    public string? Pres { get; init; }

    /// <summary>Flux RSS: how many articles, 1 to 20.</summary>
    public int? Count { get; init; }

    /// <summary>Flux RSS, one article at a time: seconds per article.</summary>
    public int? Seconds { get; init; }

    /// <summary>Flux RSS, on one line: « slow », « normal » or « fast ».</summary>
    public string? Speed { get; init; }

    public bool? ShowImage { get; init; }

    public bool? ShowSummary { get; init; }

    public bool? ShowDate { get; init; }

    public bool? ShowSource { get; init; }

    /// <summary>Météo (rule 11 quater): the point of its place, to 2 decimals; the place's name is <see cref="Text"/>.</summary>
    public double? Lat { get; init; }

    public double? Lon { get; init; }

    /// <summary>Météo: « now » (the sky and the temperature) or « days » (and the next 3 days).</summary>
    public string? Show { get; init; }

    /// <summary>Météo: « c » (°C, km/h) or « f » (°F, mph).</summary>
    public string? Unit { get; init; }

    /// <summary>Météo: the lowest and highest of the day.</summary>
    public bool? MinMax { get; init; }

    /// <summary>Météo: the wind.</summary>
    public bool? Wind { get; init; }

    /// <summary>Compte à rebours (rule 11 quinquies): the moment, « 2027-03-01T09:00 » at the company's time, or empty; its title is <see cref="Text"/>.</summary>
    public string? At { get; init; }

    /// <summary>Compte à rebours: « dhm », « days » or « dhms ».</summary>
    public string? Display { get; init; }

    /// <summary>Compte à rebours: after the date, « hide » or « text ».</summary>
    public string? After { get; init; }

    /// <summary>Compte à rebours: the text after the date, until midnight.</summary>
    public string? Done { get; init; }
}

/// <summary>The closed lists of the document (compositions.md, rules 9 to 12).</summary>
public static class CompositionTypes
{
    public const string Text = "text";
    public const string Shape = "shape";
    public const string Image = "image";
    public const string Video = "video";
    public const string Qr = "qr";
    public const string Icon = "icon";
    public const string Rss = "rss";
    public const string Weather = "weather";
    public const string Countdown = "countdown";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal) { Text, Shape, Image, Video, Qr, Icon, Rss, Weather, Countdown };

    public static readonly IReadOnlySet<string> Presentations = new HashSet<string>(StringComparer.Ordinal) { "list", "article", "ticker" };

    public const int MaxArticles = 20;
    public const int MaxSecondsPerArticle = 3600;

    public static readonly IReadOnlySet<string> Fonts = new HashSet<string>(StringComparer.Ordinal) { "plex", "montserrat", "merriweather", "bebas", "mono" };

    public static readonly IReadOnlySet<string> Shapes = new HashSet<string>(StringComparer.Ordinal) { "rect", "ellipse", "pill", "frame", "line", "arrow" };

    public const int TextMaxLength = 2000;
    public const int UrlMaxLength = 500;
    public const int NameMaxLength = 60;
}
