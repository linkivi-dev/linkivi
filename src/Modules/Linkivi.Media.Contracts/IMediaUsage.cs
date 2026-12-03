namespace Linkivi.Media.Contracts;

/// <summary>
/// Something that uses a media (a playlist), where to open it, and on how many screens it is shown (spec medias.md, rule 16).
/// </summary>
public sealed record MediaUser(Guid MediaId, string Name, string Href, int Screens);

/// <summary>
/// Implemented by a module that uses media (the playlists): a media in use cannot be deleted
/// (spec medias.md, rule 9). Several modules may implement it; none means no media is in use.
/// </summary>
public interface IMediaUsage
{
    /// <summary>The names of what uses this media in the current organization, for the user to read.</summary>
    Task<IReadOnlyList<string>> UsedByAsync(Guid mediaId, CancellationToken cancellationToken = default);

    /// <summary>Every use of a media in the current organization, draft included (spec medias.md, rule 16).</summary>
    Task<IReadOnlyList<MediaUser>> UsersAsync(CancellationToken cancellationToken = default);

    /// <summary>The media used in the current organization, for the filter « Dans une liste » (spec medias.md, rule 6).</summary>
    Task<IReadOnlyList<Guid>> UsedAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// A retouched image takes the place of <paramref name="replaced"/> wherever it is used, in the drafts only: the
    /// screens show it once published (spec medias.md, rule 14).
    /// </summary>
    Task ReplaceAsync(Guid replaced, Guid replacement, CancellationToken cancellationToken = default);
}
