using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Media;

internal sealed class MediaLibrary(MediaDbContext db, MediaService media, MediaAccess access) : IMediaLibrary
{
    public async Task<IReadOnlyList<MediaSummary>> ListAsync(string? search, int count, CancellationToken cancellationToken = default)
    {
        var listing = await media.ListAsync(search, count, cancellationToken).ConfigureAwait(false);
        return listing.Cards.Take(count).Select(c => new MediaSummary(c.Id, c.Name, c.Width, c.Height)).ToList();
    }

    public async Task<IReadOnlyDictionary<Guid, MediaSummary>> FindAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var wanted = ids.Distinct().ToList();
        return await db.Items.Where(i => wanted.Contains(i.Id))
            .Select(i => new MediaSummary(i.Id, i.Name, i.Width, i.Height))
            .ToDictionaryAsync(i => i.Id, cancellationToken).ConfigureAwait(false);
    }
}
