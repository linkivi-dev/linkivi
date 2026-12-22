using Linkivi.Media.Videos;
using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Media.Storage;

/// <summary>The files of an organization whose data is erased (facturation.md, rule 4); the rows go with the module's database.</summary>
internal sealed class MediaFilesEraser(IMediaStorage storage) : IOrganizationDataEraser
{
    public Task EraseAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        storage.DeleteOrganizationAsync(organizationId, cancellationToken);
}

/// <summary>
/// Its videos waiting, under way or failed, whose files stand in the work folder. Runs before the module's rows go, which say which files are
/// the organization's.
/// </summary>
internal sealed class VideoSourcesEraser(MediaDbContext db, VideoQueue queue, IMediaStorage storage) : IOrganizationDataEraser
{
    public async Task EraseAsync(Guid organizationId, CancellationToken cancellationToken = default)
    {
        var videos = await db.Items.IgnoreQueryFilters().Where(i => i.OrganizationId == organizationId && i.State != MediaState.Ready)
            .Select(i => i.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var id in videos)
        {
            if (!queue.Stop(id, VideoStop.Deleted))
            {
                VideoQueue.Clean(storage.WorkFolder, id);
            }
        }
    }
}
