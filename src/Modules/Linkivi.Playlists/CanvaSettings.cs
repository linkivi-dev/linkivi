namespace Linkivi.Playlists;

/// <summary>
/// The settings of a Canva content, kept as JSON in the content (applications.md, rules 88 to 93; ADR 0036): the design, the export whose
/// pages it shows, and how they are shown. The pages are written once the export is done; until then the content waits, out of the screens.
/// </summary>
public sealed record CanvaSettings
{
    public const int MaxPages = 100;

    /// <summary>The export of the Canva module that makes the pages (<see cref="Canva.Contracts.ICanvaDesigns"/>).</summary>
    public Guid ExportId { get; init; }

    public string DesignId { get; init; } = "";

    /// <summary>The title of the design in Canva, when it was added.</summary>
    public string Title { get; init; } = "";

    /// <summary>A video design: one video, played <see cref="Plays"/> times; otherwise an image per page (rule 89).</summary>
    public bool IsVideo { get; init; }

    /// <summary>The pages Canva announced, before the export gives them.</summary>
    public int PageCount { get; init; } = 1;

    /// <summary>The shape of the design, for the « Pas au format des écrans » warning.</summary>
    public int Width { get; init; }

    public int Height { get; init; }

    /// <summary>The media of the exported pages, in Canva's order; the video of a video design.</summary>
    public IReadOnlyList<Guid> Pages { get; init; } = [];

    public int VideoSeconds { get; init; }

    public DateTimeOffset? ExportedAt { get; init; }

    /// <summary>One duration for every page (rule 90).</summary>
    public int SecondsPerPage { get; init; } = 10;

    /// <summary>Video design: 1 to <see cref="ContentSettings.MaxPlays"/>.</summary>
    public int Plays { get; init; } = 1;

    /// <summary>Video design: 0 without sound (the default), otherwise 1 to 100 %.</summary>
    public int Volume { get; init; }

    /// <summary><see cref="SlideshowSettings.Fade"/> (the default), <see cref="SlideshowSettings.Slide"/> or <see cref="SlideshowSettings.NoTransition"/> (rule 91).</summary>
    public string Transition { get; init; } = SlideshowSettings.Fade;

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    /// <summary>The name in the playlist; null for the design's title.</summary>
    public string? Name { get; init; }

    public string NameShown => Name ?? Title;

    /// <summary>How long the content lasts: the pages exported, or announced while the export runs, each for its duration; the video times its plays.</summary>
    public int TotalSeconds => IsVideo
        ? Math.Max(Applications.MinSeconds, VideoSeconds) * Plays
        : Math.Max(1, Pages.Count > 0 ? Pages.Count : PageCount) * SecondsPerPage;

    /// <summary>The pages as a Diaporama images or Diaporama vidéos would play them: each page whole on a blurred background, a video on black (rules 89 and 91).</summary>
    public SlideshowSettings AsSlideshow() => new()
    {
        Media = IsVideo
            ? Pages.Take(1).Select(p => new SlideshowMedia(p, Seconds: Math.Max(Applications.MinSeconds, VideoSeconds)) { Plays = Plays }).ToList()
            : Pages.Take(MaxPages).Select(p => new SlideshowMedia(p)).ToList(),
        SecondsPerImage = SecondsPerPage,
        Transition = IsVideo ? SlideshowSettings.NoTransition : Transition,
        Background = IsVideo ? ContentSettings.Black : ContentSettings.Blur,
        Volume = Volume,
        From = From,
        To = To,
        Name = NameShown,
    };

    /// <summary>The application whose slideshow the pages play as.</summary>
    public string SlidesApplication => IsVideo ? Applications.VideoSlides : Applications.ImageSlides;
}
