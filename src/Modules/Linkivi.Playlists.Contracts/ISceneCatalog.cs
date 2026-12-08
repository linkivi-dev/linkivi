namespace Linkivi.Playlists.Contracts;

/// <summary>
/// A scene as a playlist offers it as a content (scenes.md, rule 18): its name, its format, how many parts it has and the playlists its parts
/// play, which may not hold a scene (rule 7 ter).
/// </summary>
public sealed record SceneSummary(Guid Id, string Name, bool Portrait, int Parts, IReadOnlyList<Guid> Playlists)
{
    /// <summary>The share of each part: 1 or 2 thirds, or halves.</summary>
    public IReadOnlyList<int> Weights { get; init; } = [1];
}

/// <summary>Implemented by the module that holds the scenes (the screens): the scenes a playlist may play, by name. None means no scene.</summary>
public interface ISceneCatalog
{
    Task<IReadOnlyList<SceneSummary>> ListAsync(CancellationToken cancellationToken = default);
}
