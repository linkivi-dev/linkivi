using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Media;

internal sealed class MediaSpace(MediaDbContext db) : IMediaSpace
{
    public Task<long> UsedAsync(CancellationToken cancellationToken = default) =>
        db.Items.SumAsync(i => i.State == MediaState.Converting ? i.SourceSize ?? 0 : i.Size, cancellationToken);
}
