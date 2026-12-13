using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Media;

/// <summary>The files other modules keep with their contents (ADR 0036 and 0037): imported like the others, out of the library, without a line in the journal.</summary>
internal sealed partial class MediaService : IAttachedMedia
{
    public Task<ImportedFile> AttachAsync(UploadedFile file, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        access.DemandEdit();
        return ImportOneAsync(file, attached: true, cancellationToken);
    }

    public async Task<int> ForgetUnusedAsync(CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        var attached = await db.Items.Where(i => i.Attached).ToListAsync(cancellationToken).ConfigureAwait(false);
        if (attached.Count == 0)
        {
            return 0;
        }

        var used = new HashSet<Guid>();
        foreach (var usage in usages)
        {
            used.UnionWith(await usage.UsedAsync(cancellationToken).ConfigureAwait(false));
        }

        var unused = attached.Where(i => !used.Contains(i.Id)).ToList();
        foreach (var item in unused)
        {
            queue.Cancel(item.Id);
            await ForgetAsync(item, cancellationToken).ConfigureAwait(false);
        }

        return unused.Count;
    }
}
