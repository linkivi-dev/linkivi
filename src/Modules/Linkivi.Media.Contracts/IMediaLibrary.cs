namespace Linkivi.Media.Contracts;

/// <summary>An image of the library as other modules show it; its thumbnail is at <c>/media/{Id}/thumbnail</c>.</summary>
public sealed record MediaSummary(Guid Id, string Name, int Width, int Height);

/// <summary>The media library of the current organization, read by the modules that use media (the playlists).</summary>
public interface IMediaLibrary
{
    /// <summary>The most recent first, filtered by name, at most <paramref name="count"/>.</summary>
    Task<IReadOnlyList<MediaSummary>> ListAsync(string? search, int count, CancellationToken cancellationToken = default);

    /// <summary>Those of these media that exist in the current organization.</summary>
    Task<IReadOnlyDictionary<Guid, MediaSummary>> FindAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default);
}
