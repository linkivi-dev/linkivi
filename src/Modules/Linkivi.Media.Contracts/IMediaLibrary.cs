namespace Linkivi.Media.Contracts;

/// <summary>An image of the library as other modules show it; its thumbnail is at <c>/media/{Id}/thumbnail</c>.</summary>
public sealed record MediaSummary(Guid Id, string Name, int Width, int Height);

/// <summary>The file of a media, to send as it is.</summary>
public sealed record MediaFile(Stream Content, string ContentType);

/// <summary>The media library of the current organization, read by the modules that use media (the playlists).</summary>
public interface IMediaLibrary
{
    /// <summary>The most recent first, filtered by name, at most <paramref name="count"/>.</summary>
    Task<IReadOnlyList<MediaSummary>> ListAsync(string? search, int count, CancellationToken cancellationToken = default);

    /// <summary>Those of these media that exist in the current organization.</summary>
    Task<IReadOnlyDictionary<Guid, MediaSummary>> FindAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default);

    /// <summary>
    /// The file of a media of the current organization, or null. Nobody needs to be signed in: the
    /// caller has checked that the request may read it (a screen reads the images it shows).
    /// </summary>
    Task<MediaFile?> OpenAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Imports files into the library as the Médias page does (rules 1 to 5); at most <see cref="ImportLimits.MaxFiles"/> at a time.</summary>
    Task<IReadOnlyList<ImportedFile>> ImportAsync(IReadOnlyList<UploadedFile> files, CancellationToken cancellationToken = default);
}
