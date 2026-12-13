using Microsoft.EntityFrameworkCore;

namespace Linkivi.Media;

/// <summary>A video whose conversion failed, kept on the home page until it is deleted (spec accueil.md, rule 8).</summary>
public sealed record FailedMedia(Guid Id, string Name, DateTimeOffset CreatedAt);

/// <summary>
/// The library on the home page (rule 7): <paramref name="Bytes"/> counts every stored file, the hidden originals
/// and retouched versions included; the images and videos are those of the library.
/// </summary>
public sealed record MediaOverview(long Bytes, int Images, int Videos, IReadOnlyList<FailedMedia> Failed)
{
    public int Count => Images + Videos;
}

/// <summary>What the home page says of the media library.</summary>
public interface IMediaOverview
{
    Task<MediaOverview> ReadAsync(CancellationToken cancellationToken = default);
}

internal sealed class MediaOverviewReader(MediaDbContext db, MediaAccess access) : IMediaOverview
{
    public async Task<MediaOverview> ReadAsync(CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var bytes = await db.Items.SumAsync(i => i.Size, cancellationToken).ConfigureAwait(false);
        var kinds = await db.Items.Where(i => i.ReplacedById == null && !i.Attached).GroupBy(i => i.Kind)
            .Select(g => new { Kind = g.Key, Count = g.Count() }).ToListAsync(cancellationToken).ConfigureAwait(false);
        var failed = await db.Items.Where(i => i.ReplacedById == null && !i.Attached && i.State == MediaState.Failed).OrderByDescending(i => i.CreatedAt)
            .Select(i => new FailedMedia(i.Id, i.Name, i.CreatedAt)).ToListAsync(cancellationToken).ConfigureAwait(false);
        return new MediaOverview(
            bytes, kinds.SingleOrDefault(k => k.Kind == MediaKind.Image)?.Count ?? 0, kinds.SingleOrDefault(k => k.Kind == MediaKind.Video)?.Count ?? 0, failed);
    }
}
