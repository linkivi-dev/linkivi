namespace Linkivi.Playlists.Contracts;

/// <summary>A composition of the library as a part of a scene offers it: its name and its size.</summary>
public sealed record CompositionSummary(Guid Id, string Name, int W, int H);

/// <summary>
/// The compositions of the company for the fixed parts of the scenes (scenes.md, rule 7 bis; compositions.md, rule 2 ter): the library, and
/// each page as « Publier » would send it now.
/// </summary>
public interface ICompositionCatalog
{
    Task<IReadOnlyList<CompositionSummary>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>The compositions that exist among <paramref name="ids"/>, as contents of <paramref name="seconds"/>: their page and media as they are now.</summary>
    Task<IReadOnlyDictionary<Guid, PublishedContent>> ContentsAsync(IEnumerable<Guid> ids, int seconds, CancellationToken cancellationToken = default);
}

/// <summary>Implemented by the module that holds the scenes: the scenes whose fixed part shows a composition, by name; none means it may go.</summary>
public interface ICompositionUsage
{
    Task<IReadOnlyList<string>> ScenesAsync(Guid compositionId, CancellationToken cancellationToken = default);
}
