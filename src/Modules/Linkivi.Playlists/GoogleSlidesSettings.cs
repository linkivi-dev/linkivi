namespace Linkivi.Playlists;

/// <summary>
/// The settings of a Google Slides content, kept as JSON in the content (applications.md, rules 122 to 127; ADR 0043): the presentation, the
/// copy whose slides it shows, and how they are shown.
/// </summary>
public sealed record GoogleSlidesSettings : PagesSettings
{
    public string FileId { get; init; } = "";

    /// <summary>The copy of the Google module whose slides the content shows (<see cref="Google.Contracts.IGoogleFiles"/>).</summary>
    public Guid CopyId { get; init; }

    /// <summary>The numbers, from 1, of the slides Google Slides skips: « Toutes » leaves them out, a tick puts one back (rule 126).</summary>
    public IReadOnlyList<int> Skipped { get; init; } = [];

    /// <summary>Google's stable ids of the slides shown, in order: a slide chosen stays chosen once the presentation is reordered (rule 126).</summary>
    public IReadOnlyList<string> SlideIds { get; init; } = [];

    public DateTimeOffset? CopiedAt { get; init; }

    /// <summary>When the presentation copied was last changed in Google: a later change says « Modifié dans Google ».</summary>
    public DateTimeOffset? FileUpdatedAt { get; init; }

    /// <summary>The copy of « Mettre à jour depuis Google » while it runs, or once it failed; the slides shown stay those of <see cref="CopyId"/>.</summary>
    public Guid? UpdateId { get; init; }

    /// <summary>The copy « Mise à jour automatique » started: once it is <see cref="CopyId"/>, the row says « Mis à jour automatiquement le … ».</summary>
    public Guid? AutoCopyId { get; init; }

    public bool AutoUpdated => AutoCopyId is { } auto && auto == CopyId && CopiedAt is not null;

    public override bool Passes(int number) => AllPages ? !Skipped.Contains(number) : Chosen.Contains(number);
}
