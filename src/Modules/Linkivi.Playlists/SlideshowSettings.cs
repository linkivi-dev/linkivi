namespace Linkivi.Playlists;

/// <summary>
/// A media of a slideshow, in its place. For a video, <paramref name="Start"/> and <paramref name="End"/> are the extract in
/// seconds (null: the start and the end of the video) and <paramref name="Seconds"/> its length, kept when the slideshow is saved so that
/// publishing needs no library; for an image, <paramref name="FocusX"/> and <paramref name="FocusY"/> are the point kept when it fills
/// the screen, in percent (applications.md, rules 33 to 39).
/// </summary>
public sealed record SlideshowMedia(Guid MediaId, int? Start = null, int? End = null, int FocusX = 50, int FocusY = 50, int Seconds = 0)
{
    /// <summary>The extract of a video of <paramref name="length"/> seconds: the whole video, or its first 60 minutes.</summary>
    public (int Start, int End) ExtractOf(int length)
    {
        var start = Math.Clamp(Start ?? 0, 0, Math.Max(0, length - 1));
        var end = Math.Clamp(End ?? Math.Min(length, start + Applications.MaxSeconds), start + 1, Math.Max(start + 1, length));
        return (start, end);
    }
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
    public const string Alternate = "alternate";
    public const int MinMedia = 1;
    public const int MaxMedia = 100;

    /// <summary>The media, in the order of the slideshow.</summary>
    public IReadOnlyList<SlideshowMedia> Media { get; init; } = [];

    /// <summary>Images only: how long each one stays, the same for all (rule 36).</summary>
    public int SecondsPerImage { get; init; } = 10;

    /// <summary><see cref="Sequence"/> or <see cref="Random"/> (rule 38).</summary>
    public string Order { get; init; } = Sequence;

    /// <summary>
    /// Images: <see cref="Fade"/>, <see cref="Slide"/> or <see cref="NoTransition"/>; videos: <see cref="NoTransition"/> or <see cref="FadeBlack"/>;
    /// null for the application's default (rule 39).
    /// </summary>
    public string? Transition { get; init; }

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

    public string TransitionFor(string application) => Transition ?? (application == Applications.VideoSlides ? NoTransition : Fade);

    public string BackgroundFor(string application) => Background ?? (application == Applications.VideoSlides ? ContentSettings.Black : ContentSettings.Blur);

    /// <summary>How long the slideshow lasts: the images times their duration, or the sum of the extracts (rules 36 and 37).</summary>
    public int TotalSeconds(string application) =>
        application == Applications.VideoSlides ? Media.Sum(m => m.Seconds) : Media.Count * SecondsPerImage;
}
