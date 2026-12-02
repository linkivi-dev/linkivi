namespace Linkivi.Media.Contracts;

/// <summary>
/// Implemented by a module that uses media (the playlists): a media in use cannot be deleted
/// (spec medias.md, rule 9). Several modules may implement it; none means no media is in use.
/// </summary>
public interface IMediaUsage
{
    /// <summary>The names of what uses this media in the current organization, for the user to read.</summary>
    Task<IReadOnlyList<string>> UsedByAsync(Guid mediaId, CancellationToken cancellationToken = default);

    /// <summary>The media used in the current organization, for the filter « Dans une liste » (spec medias.md, rule 6).</summary>
    Task<IReadOnlyList<Guid>> UsedAsync(CancellationToken cancellationToken = default);
}
