using Linkivi.Media.Contracts;

namespace Linkivi.Integrations.Contracts;

/// <summary>
/// The object store plugged in Console › Intégrations (administration.md, rule 24; ADR 0041), read by the media module. The server's
/// configuration (<c>Storage:S3:*</c>) wins when it gives the keys.
/// </summary>
public interface IMediaStoreKeys
{
    /// <summary>Null while the media stay on the server's disk.</summary>
    Task<ObjectStoreKeys?> GetAsync(CancellationToken cancellationToken = default);
}
