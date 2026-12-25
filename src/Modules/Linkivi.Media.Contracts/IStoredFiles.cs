namespace Linkivi.Media.Contracts;

/// <summary>
/// The files another module keeps for the current organization where the media live (ADR 0009, 0041 and 0053): on the server's disk or in the
/// object store, erased with the organization.
/// </summary>
public interface IStoredFiles
{
    Task WriteAsync(Guid id, string extension, Stream content, CancellationToken cancellationToken = default);

    /// <summary>The file, or null when it does not exist.</summary>
    Task<Stream?> OpenAsync(Guid id, string extension, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid id, string extension, CancellationToken cancellationToken = default);
}

/// <summary>The space that the files of another module take in the storage of the current organization (medias.md, rule 10).</summary>
public interface IStoredSpace
{
    Task<long> UsedAsync(CancellationToken cancellationToken = default);
}
