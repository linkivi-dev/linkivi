namespace Linkivi.Media.Storage;

/// <summary>
/// Where the files of the media live (ADR 0009). The disk first; an object store later only
/// changes the implementation. Keys look like « organization/media.ext ».
/// </summary>
internal interface IMediaStorage
{
    Task WriteAsync(string key, Stream content, CancellationToken cancellationToken = default);

    /// <summary>A local folder for files being worked on (videos waiting for their conversion).</summary>
    string WorkFolder { get; }

    /// <summary>Takes a finished file of <see cref="WorkFolder"/> as the file of <paramref name="key"/>.</summary>
    void MoveIn(string key, string file);

    /// <summary>The file, or null when it does not exist.</summary>
    Stream? OpenRead(string key);

    void Delete(string key);

    /// <summary>Deletes every file of the organization (facturation.md, rule 4).</summary>
    void DeleteOrganization(Guid organizationId);

    /// <summary>The path of the file on this server, for a program such as ffmpeg to read it; null when it does not exist.</summary>
    string? LocalFile(string key);
}

internal static class StorageKeys
{
    public static string File(Guid organizationId, Guid mediaId, string extension) => $"{organizationId:N}/{mediaId:N}{extension}";

    public static string Thumbnail(Guid organizationId, Guid mediaId) => $"{organizationId:N}/{mediaId:N}.thumb.jpg";

    /// <summary>The images of a video side by side, for the bar of the clip (ADR 0018).</summary>
    public static string Film(Guid organizationId, Guid mediaId) => $"{organizationId:N}/{mediaId:N}.film.jpg";
}
