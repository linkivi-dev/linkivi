namespace Linkivi.Playlists;

/// <summary>
/// What a content made of the pages of a Google file keeps, a presentation (<see cref="GoogleSlidesSettings"/>) or a document
/// (<see cref="GoogleDocsSettings"/>): the file and the copy whose pages it shows (applications.md, rules 122 to 125; ADR 0043).
/// </summary>
public abstract record GooglePagesSettings : PagesSettings
{
    public string FileId { get; init; } = "";

    /// <summary>The copy of the Google module whose pages the content shows (<see cref="Google.Contracts.IGoogleFiles"/>).</summary>
    public Guid CopyId { get; init; }

    public DateTimeOffset? CopiedAt { get; init; }

    /// <summary>When the file copied was last changed in Google: a later change says « Modifié dans Google ».</summary>
    public DateTimeOffset? FileUpdatedAt { get; init; }

    /// <summary>The copy of « Mettre à jour depuis Google » while it runs, or once it failed; the pages shown stay those of <see cref="CopyId"/>.</summary>
    public Guid? UpdateId { get; init; }

    /// <summary>The copy « Mise à jour automatique » started: once it is <see cref="CopyId"/>, the row says « Mis à jour automatiquement le … ».</summary>
    public Guid? AutoCopyId { get; init; }

    public bool AutoUpdated => AutoCopyId is { } auto && auto == CopyId && CopiedAt is not null;
}
