using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Media;

internal sealed class MediaSpace(MediaDbContext db, IEnumerable<IStoredSpace> others) : IMediaSpace
{
    public async Task<long> UsedAsync(CancellationToken cancellationToken = default)
    {
        var used = await db.Items.SumAsync(i => i.State == MediaState.Converting ? i.SourceSize ?? 0 : i.Size, cancellationToken).ConfigureAwait(false);
        foreach (var other in others)
        {
            used += await other.UsedAsync(cancellationToken).ConfigureAwait(false);
        }

        return used;
    }
}
