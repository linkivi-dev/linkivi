namespace Linkivi.Playlists;

/// <summary>
/// A media of a slideshow, in its place, with every setting of the Image or Video application (applications.md, rules 36 to 40 bis).
/// For a video, <paramref name="Start"/> and <paramref name="End"/> are the extract in seconds (null: the start and the end of the video)
/// and <paramref name="Seconds"/> its length, kept when the slideshow is saved so that publishing needs no library;
/// <paramref name="FocusX"/> and <paramref name="FocusY"/> are the point kept when it fills the screen, in percent.
/// A setting the slideshow gives to all (duration, sound, framing, motion) is null here until the media has its own.
/// </summary>
public sealed record SlideshowMedia(Guid MediaId, int? Start = null, int? End = null, int FocusX = 50, int FocusY = 50, int Seconds = 0)
{
    /// <summary>Videos: how many times the extract plays, 1 to <see cref="ContentSettings.MaxPlays"/> (rule 37).</summary>
    public int Plays { get; init; } = 1;

    /// <summary>Images: how long this one stays; null for the slideshow's duration (rule 36).</summary>
    public int? Duration { get; init; }

    /// <summary>Videos: 0 without sound, otherwise 1 to 100 %; null for the slideshow's sound (rule 41).</summary>
    public int? Volume { get; init; }

    /// <summary>The framing of this media, with <see cref="Background"/> and <see cref="BackgroundColor"/>; null for the slideshow's (rule 40).</summary>
    public string? Fit { get; init; }

    public string? Background { get; init; }

    public string? BackgroundColor { get; init; }

    /// <summary>Images: none, zoom in or zoom out; null for the slideshow's motion (rule 40).</summary>
    public string? Motion { get; init; }

    /// <summary>The days this media is shown, inside those of the slideshow (rule 42 bis).</summary>
    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    /// <summary>The extract of a video of <paramref name="length"/> seconds: the whole video, or its first 60 minutes.</summary>
    public (int Start, int End) ExtractOf(int length)
    {
        var start = Math.Clamp(Start ?? 0, 0, Math.Max(0, length - 1));
        var end = Math.Clamp(End ?? Math.Min(length, start + Applications.MaxSeconds), start + 1, Math.Max(start + 1, length));
        return (start, end);
    }

    /// <summary>Whether this media has a setting of its own where the slideshow gives one to all.</summary>
    public bool HasOwn => Duration is not null || Volume is not null || Fit is not null || Motion is not null;
}

/// <summary>
/// The settings of a Diaporama images or Diaporama vidéos content, kept as JSON in the content (applications.md, rules 33 to 43).
/// A setting missing from the JSON reads as its default.
/// </summary>
public sealed record SlideshowSettings
{
    public const string Sequence = "sequence";
    public const string Random = "random";
    public const string Fade = "fade";
    public const string Slide = "slide";
    public const string NoTransition = "none";
    public const string FadeBlack = "fade-black";
    public const string Slow = "slow";
    public const string NormalSpeed = "normal";
    public const string Fast = "fast";
    public const string Alternate = "alternate";
    public const int MinMedia = 1;
    public const int MaxMedia = 100;

    /// <summary>The media, in the order of the slideshow.</summary>
    public IReadOnlyList<SlideshowMedia> Media { get; init; } = [];

    /// <summary>Images only: how long each one stays, unless it has its own duration (rule 36).</summary>
    public int SecondsPerImage { get; init; } = 10;

    /// <summary><see cref="Sequence"/> or <see cref="Random"/> (rule 38).</summary>
    public string Order { get; init; } = Sequence;

    /// <summary>
    /// Images: <see cref="Fade"/>, <see cref="Slide"/> or <see cref="NoTransition"/>; videos: <see cref="NoTransition"/> or <see cref="FadeBlack"/>;
    /// null for the application's default (rule 39).
    /// </summary>
    public string? Transition { get; init; }

    /// <summary><see cref="Slow"/>, <see cref="NormalSpeed"/> or <see cref="Fast"/>, kept even without transition (rule 39 bis).</summary>
    public string TransitionSpeed { get; init; } = NormalSpeed;

    /// <summary>Images only: none, zoom in, zoom out or <see cref="Alternate"/> (rule 40).</summary>
    public string Motion { get; init; } = ContentSettings.NoMotion;

    /// <summary><see cref="ContentSettings.Whole"/> or <see cref="ContentSettings.Fill"/>, for every media (rule 40).</summary>
    public string Fit { get; init; } = ContentSettings.Whole;

    /// <summary><see cref="ContentSettings.Blur"/>, <see cref="ContentSettings.Black"/> or <see cref="ContentSettings.Color"/>; null for the application's default.</summary>
    public string? Background { get; init; }

    public string? BackgroundColor { get; init; }

    /// <summary>Videos only: 0 without sound, otherwise 1 to 100 % of the device's volume, the same for every video (rule 41).</summary>
    public int Volume { get; init; }

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    /// <summary>The name in the playlist (rule 42).</summary>
    public string? Name { get; init; }

    /// <summary>The speed posted by a window; anything else is « Normal ».</summary>
    public static string SpeedOf(string? text) => text is Slow or Fast ? text : NormalSpeed;

    public string TransitionFor(string application) => Transition ?? (application == Applications.VideoSlides ? NoTransition : Fade);

    public string BackgroundFor(string application) => Background ?? (application == Applications.VideoSlides ? ContentSettings.Black : ContentSettings.Blur);

    /// <summary>How long a media stays: its duration or the slideshow's for an image, its extract times its plays for a video (rules 36 and 37).</summary>
    public int SecondsOf(SlideshowMedia media, string application) =>
        application == Applications.VideoSlides ? media.Seconds * media.Plays : media.Duration ?? SecondsPerImage;

    /// <summary>How long the slideshow lasts: the sum of its media (rules 36 and 37).</summary>
    public int TotalSeconds(string application) => Media.Sum(m => SecondsOf(m, application));

    public int VolumeOf(SlideshowMedia media) => media.Volume ?? Volume;

    public string FitOf(SlideshowMedia media) => media.Fit ?? Fit;

    public string BackgroundOf(SlideshowMedia media, string application) =>
        media.Fit is null ? BackgroundFor(application) : media.Background ?? BackgroundFor(application);

    public string? ColorOf(SlideshowMedia media) => media.Fit is null ? BackgroundColor : media.BackgroundColor;

    /// <summary>The motion of the media at <paramref name="position"/> (from 0); « alternate » gives zoom in, then zoom out (rule 40).</summary>
    public string MotionOf(SlideshowMedia media, int position) =>
        media.Motion ?? (Motion == Alternate ? (position % 2 == 0 ? ContentSettings.ZoomIn : ContentSettings.ZoomOut) : Motion);

    /// <summary>The days a media is shown: those of the slideshow and its own, both (rule 42 bis).</summary>
    public (DateOnly? From, DateOnly? To) PeriodOf(SlideshowMedia media) =>
        (Later(From, media.From), Earlier(To, media.To));

    private static DateOnly? Later(DateOnly? a, DateOnly? b) => a is null ? b : b is null ? a : a > b ? a : b;

    private static DateOnly? Earlier(DateOnly? a, DateOnly? b) => a is null ? b : b is null ? a : a < b ? a : b;
}
