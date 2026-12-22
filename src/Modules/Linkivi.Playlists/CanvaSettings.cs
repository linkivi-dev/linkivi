namespace Linkivi.Playlists;

/// <summary>
/// The settings of a Canva content, kept as JSON in the content (applications.md, rules 88 to 93; ADR 0036): the design, the export whose
/// pages it shows, and how they are shown.
/// </summary>
public sealed record CanvaSettings : PagesSettings
{
    /// <summary>The export of the Canva module that makes the pages (<see cref="Canva.Contracts.ICanvaDesigns"/>).</summary>
    public Guid ExportId { get; init; }

    public string DesignId { get; init; } = "";

    /// <summary>A video design: one video, played <see cref="Plays"/> times; otherwise an image per page (rule 89).</summary>
    public bool IsVideo { get; init; }

    /// <summary>
    /// « Image fixe » (false) or « Animé » (true) as chosen (rule 99): the next export makes images or a video. Null for a content saved before
    /// the choice: it follows <see cref="IsVideo"/>. <see cref="IsVideo"/> stays what the pages shown are until that export is done.
    /// </summary>
    public bool? Animated { get; init; }

    public bool AnimatedShown => Animated ?? IsVideo;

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

    /// <summary>Video design: 1 to <see cref="ContentSettings.MaxPlays"/>.</summary>
    public int Plays { get; init; } = 1;

    /// <summary>Video design: 0 without sound (the default), otherwise 1 to 100 %.</summary>
    public int Volume { get; init; }

    public override string BackgroundShown => Background ?? (IsVideo ? ContentSettings.Black : ContentSettings.Blur);

    /// <summary>The pages that pass, each for its duration; the video times its plays.</summary>
    public override int TotalSeconds => IsVideo ? Math.Max(Applications.MinSeconds, VideoSeconds) * Plays : base.TotalSeconds;

    public override SlideshowSettings AsSlideshow() => IsVideo
        ? base.AsSlideshow() with
        {
            Media = Pages.Take(1).Select(p => new SlideshowMedia(p, Seconds: Math.Max(Applications.MinSeconds, VideoSeconds)) { Plays = Plays }).ToList(),
            Transition = SlideshowSettings.NoTransition,
            Volume = Volume,
        }
        : base.AsSlideshow();

    /// <summary>The application whose slideshow the pages play as.</summary>
    public string SlidesApplication => IsVideo ? Applications.VideoSlides : Applications.ImageSlides;
}
