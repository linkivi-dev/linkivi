namespace Linkivi.Playlists.Contracts;

/// <summary>A composition of a playlist whose page has another shape than the box it plays in.</summary>
public sealed record CompositionShape(Guid Id, string Name, int W, int H);

/// <summary>The compositions of a playlist that do not have a given shape (compositions.md, rule 2 quater), for the window of a scene.</summary>
public interface ICompositionShapes
{
    /// <summary>The compositions of the playlist, as it is now, whose page differs from <paramref name="w"/> × <paramref name="h"/> by more than 10 %.</summary>
    Task<IReadOnlyList<CompositionShape>> OddAsync(Guid playlistId, int w, int h, CancellationToken cancellationToken = default);
}
