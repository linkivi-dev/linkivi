namespace Linkivi.Media.Storage;

/// <summary>
/// Where the files of the media live (ADR 0009, ADR 0041): the server's disk, or an object store once the console plugged one. Keys look
/// like « organization/media.ext ».
/// </summary>
internal interface IMediaStorage
{
    Task WriteAsync(string key, Stream content, CancellationToken cancellationToken = default);

    /// <summary>A local folder for files being worked on (videos waiting for their conversion), always on the server's disk.</summary>
    string WorkFolder { get; }

    /// <summary>Takes a finished file of <see cref="WorkFolder"/> as the file of <paramref name="key"/>.</summary>
    Task MoveInAsync(string key, string file, CancellationToken cancellationToken = default);

    /// <summary>The file, or null when it does not exist.</summary>
    Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    /// A signed address of the file in the object store, valid one hour, for a browser or a screen to download it there (ADR 0041); null
    /// when the file is on the server's disk, or when no object store is plugged.
    /// </summary>
    Task<Uri?> LinkAsync(string key, string contentType, string? downloadName = null, CancellationToken cancellationToken = default);

    Task DeleteAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>Deletes every file of the organization (facturation.md, rule 4).</summary>
    Task DeleteOrganizationAsync(Guid organizationId, CancellationToken cancellationToken = default);

    /// <summary>The path of the file on this server's disk, for a program such as ffmpeg to read it; null when it is not there.</summary>
    string? LocalFile(string key);
}

internal static class StorageKeys
{
    public static string File(Guid organizationId, Guid mediaId, string extension) => $"{organizationId:N}/{mediaId:N}{extension}";

    public static string Thumbnail(Guid organizationId, Guid mediaId) => $"{organizationId:N}/{mediaId:N}.thumb.jpg";

    /// <summary>The images of a video side by side, for the bar of the clip (ADR 0018).</summary>
    public static string Film(Guid organizationId, Guid mediaId) => $"{organizationId:N}/{mediaId:N}.film.jpg";
}
