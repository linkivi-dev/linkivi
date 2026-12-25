using Linkivi.Media.Contracts;
using Linkivi.Media.Storage;
using Linkivi.Modularity;

namespace Linkivi.Media;

internal sealed class StoredFiles(IMediaStorage storage, ICurrentOrganization organization) : IStoredFiles
{
    public Task WriteAsync(Guid id, string extension, Stream content, CancellationToken cancellationToken = default) =>
        storage.WriteAsync(Key(id, extension), content, cancellationToken);

    public Task<Stream?> OpenAsync(Guid id, string extension, CancellationToken cancellationToken = default) =>
        storage.OpenReadAsync(Key(id, extension), cancellationToken);

    public Task DeleteAsync(Guid id, string extension, CancellationToken cancellationToken = default) =>
        storage.DeleteAsync(Key(id, extension), cancellationToken);

    private string Key(Guid id, string extension) =>
        StorageKeys.File(organization.OrganizationId ?? throw new InvalidOperationException("No organization is current."), id, extension);
}
