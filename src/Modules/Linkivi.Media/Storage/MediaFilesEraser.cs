using Linkivi.Modularity;

namespace Linkivi.Media.Storage;

/// <summary>The files of an organization whose data is erased (facturation.md, rule 4); the rows go with the module's database.</summary>
internal sealed class MediaFilesEraser(IMediaStorage storage) : IOrganizationDataEraser
{
    public Task EraseAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        storage.DeleteOrganizationAsync(organizationId, cancellationToken);
}
