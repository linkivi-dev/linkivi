namespace Linkivi.Media.Storage;

/// <summary>
/// Where the files of the media live (ADR 0009). The disk first; an object store later only
/// changes the implementation. Keys look like « organization/media.ext ».
/// </summary>
internal interface IMediaStorage
{
    Task WriteAsync(string key, Stream content, CancellationToken cancellationToken = default);

    /// <summary>The file, or null when it does not exist.</summary>
    Stream? OpenRead(string key);

    void Delete(string key);
}

internal static class StorageKeys
{
    public static string File(Guid organizationId, Guid mediaId, string extension) => $"{organizationId:N}/{mediaId:N}{extension}";

    public static string Thumbnail(Guid organizationId, Guid mediaId) => $"{organizationId:N}/{mediaId:N}.thumb.jpg";
}
