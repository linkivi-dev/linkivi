namespace Linkivi.Media.Contracts;

public enum MediaType
{
    Image,
    Video,
}

/// <summary>
/// A media of the library as other modules show it; its thumbnail is at <c>/media/{Id}/thumbnail</c>.
/// <paramref name="Duration"/> is the length of a video, in seconds; a video is <paramref name="Ready"/> once converted.
/// </summary>
public sealed record MediaSummary(Guid Id, string Name, int Width, int Height, MediaType Type = MediaType.Image, double? Duration = null, bool Ready = true, bool Failed = false)
{
    /// <summary>How far the conversion of a video went, in percent; 100 once ready.</summary>
    public int Progress { get; init; } = 100;
}

/// <summary>The file of a media, to send as it is.</summary>
public sealed record MediaFile(Stream Content, string ContentType);

/// <summary>The media library of the current organization, read by the modules that use media (the playlists).</summary>
public interface IMediaLibrary
{
    /// <summary>The media ready to use, the most recent first, filtered by name and type, at most <paramref name="count"/>.</summary>
    Task<IReadOnlyList<MediaSummary>> ListAsync(string? search, int count, MediaType? type = null, CancellationToken cancellationToken = default);

    /// <summary>Those of these media that exist in the current organization.</summary>
    Task<IReadOnlyDictionary<Guid, MediaSummary>> FindAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default);

    /// <summary>
    /// The file of a media of the current organization, or null (also for a video not yet converted). Nobody needs to be signed in: the
    /// caller has checked that the request may read it (a screen reads the images it shows).
    /// </summary>
    Task<MediaFile?> OpenAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// A signed address, valid one hour, to download the file of a media straight from the object store (ADR 0041); null when the file
    /// is on the server's disk or the media is not ready. The caller has checked, as for <see cref="OpenAsync"/>.
    /// </summary>
    Task<Uri?> LinkAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Imports files into the library as the Médias page does (rules 1 to 5); at most <see cref="ImportLimits.MaxFiles"/> at a time.</summary>
    Task<IReadOnlyList<ImportedFile>> ImportAsync(IReadOnlyList<UploadedFile> files, CancellationToken cancellationToken = default);

    /// <summary>Takes away what a copy stopped or failed brought (rule 26), without a line in the journal; a media already in use stays.</summary>
    Task DropAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);
}
