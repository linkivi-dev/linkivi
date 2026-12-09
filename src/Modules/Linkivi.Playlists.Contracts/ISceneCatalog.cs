namespace Linkivi.Playlists.Contracts;

/// <summary>
/// A scene as a playlist offers it as a content (scenes.md, rule 18): its name, its format, how many parts it has and the playlists its parts
/// play, which may not hold a scene (rule 7 ter).
/// </summary>
public sealed record SceneSummary(Guid Id, string Name, bool Portrait, int Parts, IReadOnlyList<Guid> Playlists)
{
    /// <summary>The share of each part: 1 or 2 thirds, or halves.</summary>
    public IReadOnlyList<int> Weights { get; init; } = [1];

    /// <summary>The playlist of each part, in order; null for a part with a fixed media or nothing.</summary>
    public IReadOnlyList<Guid?> PartPlaylists { get; init; } = [];

    /// <summary>The size in pixels of the part <paramref name="index"/>, from 0.</summary>
    public (int W, int H) PartSize(int index) => SceneParts.Size(Portrait, Weights, index);
}

/// <summary>Implemented by the module that holds the scenes (the screens): the scenes a playlist may play, by name. None means no scene.</summary>
public interface ISceneCatalog
{
    Task<IReadOnlyList<SceneSummary>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// The empty part <paramref name="part"/> (from 0) of the scene plays <paramref name="playlistId"/> from now on (compositions.md, rule
    /// 2 ter); false when the scene or the part does not exist, or the part already plays something.
    /// </summary>
    Task<bool> PlaceAsync(Guid sceneId, int part, Guid playlistId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The part <paramref name="part"/> (from 0) of the scene shows the composition all the time from now on, in place of what it showed (scenes.md,
    /// rule 7 bis); false when the scene or the part does not exist.
    /// </summary>
    Task<bool> PlaceFixedAsync(Guid sceneId, int part, Guid compositionId, CancellationToken cancellationToken = default);
}
