namespace Linkivi.Playlists;

/// <summary>
/// What a content made of pages taken elsewhere keeps, whatever the pages come from: a Canva design (applications.md, rules 88 to 93) or a
/// Google Slides presentation or a Google Docs document (rules 122 to 127 and 129). The pages are written once the export or the copy is done; until then the content waits,
/// out of the screens.
/// </summary>
public abstract record PagesSettings
{
    public const int MaxPages = 100;

    /// <summary>The title of the design or of the presentation, when it was last taken.</summary>
    public string Title { get; init; } = "";

    /// <summary>The pages announced, before they are there.</summary>
    public int PageCount { get; init; } = 1;

    /// <summary>The shape of the pages, for the « Pas au format des écrans » warning.</summary>
    public int Width { get; init; }

    public int Height { get; init; }

    /// <summary>The media of the pages, in order.</summary>
    public IReadOnlyList<Guid> Pages { get; init; } = [];

    /// <summary>« Toutes » (the default) follows the original; otherwise only the <see cref="Chosen"/> pages pass (rule 90).</summary>
    public bool AllPages { get; init; } = true;

    /// <summary>The numbers of the pages chosen, from 1; empty with <see cref="AllPages"/>.</summary>
    public IReadOnlyList<int> Chosen { get; init; } = [];

    /// <summary><see cref="ContentSettings.Whole"/> (the default) or <see cref="ContentSettings.Fill"/> (rule 91).</summary>
    public string Fit { get; init; } = ContentSettings.Whole;

    /// <summary>Around a page shown whole: null for the usual one, blurred, black or a colour.</summary>
    public string? Background { get; init; }

    public string? BackgroundColor { get; init; }

    /// <summary>One duration for every page (rule 90).</summary>
    public int SecondsPerPage { get; init; } = 10;

    /// <summary><see cref="SlideshowSettings.Fade"/> (the default), <see cref="SlideshowSettings.Slide"/> or <see cref="SlideshowSettings.NoTransition"/> (rule 91).</summary>
    public string Transition { get; init; } = SlideshowSettings.Fade;

    /// <summary><see cref="SlideshowSettings.Slow"/>, <see cref="SlideshowSettings.NormalSpeed"/> (the default) or <see cref="SlideshowSettings.Fast"/> (rule 39 bis).</summary>
    public string TransitionSpeed { get; init; } = SlideshowSettings.NormalSpeed;

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    /// <summary>The name in the playlist; null for <see cref="Title"/>.</summary>
    public string? Name { get; init; }

    public string NameShown => Name ?? Title;

    /// <summary>The number of pages: those there, or those announced.</summary>
    public int Count => Pages.Count > 0 ? Pages.Count : PageCount;

    /// <summary>The pages that pass, in order: all of them, or those chosen.</summary>
    public IReadOnlyList<Guid> Played => Pages.Where((_, i) => Passes(i + 1)).ToList();

    public int PlayedCount => Enumerable.Range(1, Count).Count(Passes);

    public virtual string BackgroundShown => Background ?? ContentSettings.Blur;

    /// <summary>How long the content lasts: the pages that pass, each for its duration.</summary>
    public virtual int TotalSeconds => Math.Max(1, PlayedCount) * SecondsPerPage;

    /// <summary>Whether the page <paramref name="number"/>, from 1, passes.</summary>
    public virtual bool Passes(int number) => AllPages || Chosen.Contains(number);

    /// <summary>The pages that pass as a Diaporama images would play them, framed as set (rules 89 and 91).</summary>
    public virtual SlideshowSettings AsSlideshow() => new()
    {
        Media = Played.Take(MaxPages).Select(p => new SlideshowMedia(p)).ToList(),
        SecondsPerImage = SecondsPerPage,
        Transition = Transition,
        TransitionSpeed = TransitionSpeed,
        Fit = Fit,
        Background = BackgroundShown,
        BackgroundColor = BackgroundColor,
        From = From,
        To = To,
        Name = NameShown,
    };
}
