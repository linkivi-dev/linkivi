using Microsoft.EntityFrameworkCore;

namespace Linkivi.Media;

/// <summary>A media among the others of the page: its place (from 1), the media before and after it, and the strip of the viewer.</summary>
public sealed record MediaRow(int Position, int Total, Guid? Previous, Guid? Next, IReadOnlyList<MediaCard> Strip);

/// <summary>The order of the library and the media it no longer shows (spec medias.md, rules 6, 13 and 14).</summary>
internal sealed partial class MediaService
{
    /// <summary>The media the library shows: not those a retouched image took the place of, nor those kept with a content of another module.</summary>
    private IQueryable<MediaItem> Library => db.Items.Where(i => i.ReplacedById == null && !i.Attached);

    /// <summary>
    /// Where <paramref name="id"/> stands among the media chosen by <paramref name="filter"/>, in the page's order: the
    /// viewer goes from one to the next and shows a strip of up to <paramref name="strip"/> media around it (rule 13).
    /// Position 0 when the filters no longer choose it.
    /// </summary>
    public async Task<MediaRow> RowAsync(MediaFilter filter, Guid id, int strip = 9, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        access.DemandView();
        var items = await FilteredAsync(Library, filter, cancellationToken).ConfigureAwait(false);
        var ids = await Sorted(items, filter.Sort).Select(i => i.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
        var index = ids.IndexOf(id);
        if (index < 0)
        {
            return new MediaRow(0, ids.Count, null, null, []);
        }

        var first = Math.Clamp(index - (strip / 2), 0, Math.Max(0, ids.Count - strip));
        var window = ids.Skip(first).Take(strip).ToList();
        var cards = await Library.Where(i => window.Contains(i.Id))
            .Select(i => new MediaCard(i.Id, i.Name, i.Width, i.Height, i.Size, i.Kind, i.State, i.Progress, i.Duration))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return new MediaRow(
            index + 1, ids.Count, index > 0 ? ids[index - 1] : null, index < ids.Count - 1 ? ids[index + 1] : null,
            [.. window.Select(w => cards.Single(c => c.Id == w))]);
    }

    /// <summary>Removes a media hidden by a retouch once nothing uses it any more, its files with it.</summary>
    internal async Task ForgetIfUnusedAsync(MediaItem hidden, CancellationToken cancellationToken)
    {
        if ((await UsedByAsync(hidden.Id, cancellationToken).ConfigureAwait(false)).Count == 0)
        {
            await ForgetAsync(hidden, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task ForgetAsync(MediaItem item, CancellationToken cancellationToken)
    {
        db.Items.Remove(item);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        if (item.State != MediaState.Ready && queue.Running?.Id != item.Id)
        {
            Videos.VideoQueue.Clean(storage.WorkFolder, item.Id);
        }

        await storage.DeleteAsync(Storage.StorageKeys.File(item.OrganizationId, item.Id, item.Extension), CancellationToken.None).ConfigureAwait(false);
        await storage.DeleteAsync(Storage.StorageKeys.Thumbnail(item.OrganizationId, item.Id), CancellationToken.None).ConfigureAwait(false);
        await storage.DeleteAsync(Storage.StorageKeys.Film(item.OrganizationId, item.Id), CancellationToken.None).ConfigureAwait(false);
    }

    private static IOrderedQueryable<MediaItem> Sorted(IQueryable<MediaItem> items, MediaSort sort) => (sort switch
    {
        MediaSort.Name => items.OrderBy(i => i.Name),
        MediaSort.Size => items.OrderByDescending(i => i.Size),
        _ => items.OrderByDescending(i => i.CreatedAt),
    }).ThenByDescending(i => i.Id);
}
