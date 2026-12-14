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

    /// <summary>
    /// « Image fixe » (false) or « Animé » (true) as chosen (rule 99): the next export makes images or a video. Null for a content saved before
    /// the choice: it follows <see cref="IsVideo"/>. <see cref="IsVideo"/> stays what the pages shown are until that export is done.
    /// </summary>
    public bool? Animated { get; init; }

    public bool AnimatedShown => Animated ?? IsVideo;

    /// <summary>The pages Canva announced, before the export gives them.</summary>
    public int PageCount { get; init; } = 1;

    /// <summary>The shape of the design, for the « Pas au format des écrans » warning.</summary>
    public int Width { get; init; }

    public int Height { get; init; }

    /// <summary>The media of the exported pages, in Canva's order; the video of a video design.</summary>
    public IReadOnlyList<Guid> Pages { get; init; } = [];

    public int VideoSeconds { get; init; }

    public DateTimeOffset? ExportedAt { get; init; }

    /// <summary>When the design exported was last changed in Canva: a later change says « Modifié dans Canva » (rule 92).</summary>
    public DateTimeOffset? DesignUpdatedAt { get; init; }

    /// <summary>The export of « Mettre à jour depuis Canva » while it runs, or once it failed; the pages shown stay those of <see cref="ExportId"/>.</summary>
    public Guid? UpdateId { get; init; }

    /// <summary>
    /// The export « Mise à jour automatique » started (rule 101): once it is <see cref="ExportId"/>, the pages shown say « Mis à jour
    /// automatiquement le … ».
    /// </summary>
    public Guid? AutoExportId { get; init; }

    public bool AutoUpdated => AutoExportId is { } auto && auto == ExportId && ExportedAt is not null;

    /// <summary>« Toutes les pages » (the default) follows the design; otherwise only the <see cref="Chosen"/> pages pass (rule 90).</summary>
    public bool AllPages { get; init; } = true;

    /// <summary>The numbers of the pages chosen, from 1, in Canva's order; a page that leaves the design at an update leaves the choice.</summary>
    public IReadOnlyList<int> Chosen { get; init; } = [];

    /// <summary><see cref="ContentSettings.Whole"/> (the default) or <see cref="ContentSettings.Fill"/> (rule 91).</summary>
    public string Fit { get; init; } = ContentSettings.Whole;

    /// <summary>Around a page shown whole: blurred (the default for pages), black (the default for a video) or a colour.</summary>
    public string? Background { get; init; }

    public string? BackgroundColor { get; init; }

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

    /// <summary>The pages that pass: all of them, or those chosen, in Canva's order.</summary>
    public IReadOnlyList<Guid> Played => AllPages ? Pages : Pages.Where((_, i) => Chosen.Contains(i + 1)).ToList();

    /// <summary>How many pages pass: those exported, or announced while the export runs.</summary>
    public int PlayedCount => AllPages ? (Pages.Count > 0 ? Pages.Count : PageCount) : Chosen.Count(n => n <= (Pages.Count > 0 ? Pages.Count : PageCount));

    public string BackgroundShown => Background ?? (IsVideo ? ContentSettings.Black : ContentSettings.Blur);

    /// <summary>How long the content lasts: the pages that pass, each for its duration; the video times its plays.</summary>
    public int TotalSeconds => IsVideo
        ? Math.Max(Applications.MinSeconds, VideoSeconds) * Plays
        : Math.Max(1, PlayedCount) * SecondsPerPage;

    /// <summary>The pages that pass as a Diaporama images or Diaporama vidéos would play them, framed as set (rules 89 and 91).</summary>
    public SlideshowSettings AsSlideshow() => new()
    {
        Media = IsVideo
            ? Pages.Take(1).Select(p => new SlideshowMedia(p, Seconds: Math.Max(Applications.MinSeconds, VideoSeconds)) { Plays = Plays }).ToList()
            : Played.Take(MaxPages).Select(p => new SlideshowMedia(p)).ToList(),
        SecondsPerImage = SecondsPerPage,
        Transition = IsVideo ? SlideshowSettings.NoTransition : Transition,
        Fit = Fit,
        Background = BackgroundShown,
        BackgroundColor = BackgroundColor,
        Volume = Volume,
        From = From,
        To = To,
        Name = NameShown,
    };

    /// <summary>The application whose slideshow the pages play as.</summary>
    public string SlidesApplication => IsVideo ? Applications.VideoSlides : Applications.ImageSlides;
}
