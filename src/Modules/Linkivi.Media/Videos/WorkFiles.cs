using Linkivi.Media.Contracts;
using Linkivi.Media.Storage;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Media.Videos;

/// <summary>
/// The files of the work folder (administration.md, rule 31). A file serves a video being converted, waiting, or failed for less than
/// <see cref="IVideoConversions.SourceKept"/>; the others, no longer written for a while, are forgotten.
/// </summary>
internal sealed class WorkFiles(MediaDbContext db, IMediaStorage storage, TimeProvider clock)
{
    /// <summary>An import still under way writes its file before its video is known: it is left alone.</summary>
    public static readonly TimeSpan Settling = TimeSpan.FromHours(1);

    public IReadOnlyList<FileInfo> All() => new DirectoryInfo(storage.WorkFolder).GetFiles();

    public async Task<IReadOnlyList<FileInfo>> ForgottenAsync(TimeSpan untouched, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var keptSince = now - IVideoConversions.SourceKept;
        var kept = await db.Items.IgnoreQueryFilters()
            .Where(i => i.State == MediaState.Converting || (i.State == MediaState.Failed && i.FailedAt > keptSince))
            .Select(i => i.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
        var names = kept.Select(id => id.ToString("N")).ToHashSet();
        return [.. All().Where(f => !names.Contains(f.Name.Split('.')[0]) && f.LastWriteTimeUtc < now - untouched)];
    }

    public async Task<long> CleanAsync(TimeSpan untouched, CancellationToken cancellationToken)
    {
        var bytes = 0L;
        foreach (var file in await ForgottenAsync(untouched, cancellationToken).ConfigureAwait(false))
        {
            var length = file.Length;
            file.Delete();
            bytes += length;
        }

        return bytes;
    }
}
