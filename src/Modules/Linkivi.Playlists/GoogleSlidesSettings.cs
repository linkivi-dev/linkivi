namespace Linkivi.Playlists;

/// <summary>
/// The settings of a Google Slides content, kept as JSON in the content (applications.md, rules 122 to 127; ADR 0043): the presentation, the
/// copy whose slides it shows, and how they are shown.
/// </summary>
public sealed record GoogleSlidesSettings : GooglePagesSettings
{
    /// <summary>The numbers, from 1, of the slides Google Slides skips: « Toutes » leaves them out, a tick puts one back (rule 126).</summary>
    public IReadOnlyList<int> Skipped { get; init; } = [];

    /// <summary>Google's stable ids of the slides shown, in order: a slide chosen stays chosen once the presentation is reordered (rule 126).</summary>
    public IReadOnlyList<string> SlideIds { get; init; } = [];

    public override bool Passes(int number) => AllPages ? !Skipped.Contains(number) : Chosen.Contains(number);
}
