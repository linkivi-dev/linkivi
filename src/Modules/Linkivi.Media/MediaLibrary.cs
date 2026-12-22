using Linkivi.Media.Contracts;
using Linkivi.Media.Storage;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Media;

internal sealed class MediaLibrary(MediaDbContext db, MediaService media, MediaAccess access, IMediaStorage storage) : IMediaLibrary
{
    public async Task<IReadOnlyList<MediaSummary>> ListAsync(string? search, int count, MediaType? type = null, CancellationToken cancellationToken = default)
    {
        var kind = type switch { MediaType.Image => MediaKind.Image, MediaType.Video => MediaKind.Video, _ => (MediaKind?)null };
        var listing = await media.ListAsync(new MediaFilter(search, kind), count, readyOnly: true, cancellationToken).ConfigureAwait(false);
        return listing.Cards.Take(count)
            .Select(c => new MediaSummary(c.Id, c.Name, c.Width, c.Height, TypeOf(c.Kind), c.Duration)).ToList();
    }

    public async Task<IReadOnlyDictionary<Guid, MediaSummary>> FindAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var wanted = ids.Distinct().ToList();
        var found = await db.Items.Where(i => wanted.Contains(i.Id))
            .Select(i => new { i.Id, i.Name, i.Width, i.Height, i.Kind, i.Duration, i.State, i.Progress })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return found.ToDictionary(i => i.Id, i => new MediaSummary(i.Id, i.Name, i.Width, i.Height, TypeOf(i.Kind), i.Duration, i.State == MediaState.Ready, i.State == MediaState.Failed)
        {
            Progress = i.State == MediaState.Ready ? 100 : i.Progress,
        });
    }

    public Task<IReadOnlyList<ImportedFile>> ImportAsync(IReadOnlyList<UploadedFile> files, CancellationToken cancellationToken = default) =>
        media.ImportAsync(files, cancellationToken);

    public Task DropAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default) => media.DropAsync(ids, cancellationToken);

    public async Task<MediaFile?> OpenAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await db.Items.Where(i => i.Id == id && i.State == MediaState.Ready)
            .Select(i => new { i.OrganizationId, i.Extension, i.ContentType })
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return item is not null && await storage.OpenReadAsync(StorageKeys.File(item.OrganizationId, id, item.Extension), cancellationToken).ConfigureAwait(false) is { } file
            ? new MediaFile(file, item.ContentType)
            : null;
    }

    public async Task<Uri?> LinkAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await db.Items.Where(i => i.Id == id && i.State == MediaState.Ready)
            .Select(i => new { i.OrganizationId, i.Extension, i.ContentType })
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return item is null ? null : await storage.LinkAsync(StorageKeys.File(item.OrganizationId, id, item.Extension), item.ContentType, null, cancellationToken).ConfigureAwait(false);
    }

    private static MediaType TypeOf(MediaKind kind) => kind == MediaKind.Video ? MediaType.Video : MediaType.Image;
}
