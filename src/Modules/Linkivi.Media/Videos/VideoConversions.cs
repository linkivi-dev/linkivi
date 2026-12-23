using Linkivi.Media.Contracts;
using Linkivi.Media.Storage;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Media.Videos;

/// <summary>What Console › État du serveur reads and asks of the conversions (administration.md, rules 30 and 31).</summary>
internal sealed class VideoConversions(MediaDbContext db, VideoQueue queue, WorkFiles files, IMediaStorage storage, MediaMove move, TimeProvider clock)
    : IVideoConversions
{
    public async Task<ConversionOverview> ReadAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var failedSince = now - IVideoConversions.SourceKept;
        var items = await db.Items.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.State == MediaState.Converting || (i.State == MediaState.Failed && i.FailedAt > failedSince))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var running = queue.Running;
        var videos = items.Select(i => Row(i, running, now)).OrderBy(v => v.State).ThenBy(v => v.State == ConversionState.Failed ? -v.Since.Ticks : v.Since.Ticks);
        var forgotten = await files.ForgottenAsync(WorkFiles.Settling, cancellationToken).ConfigureAwait(false);
        return new ConversionOverview([.. videos], files.All().Sum(f => f.Length), forgotten.Count, forgotten.Sum(f => f.Length), move.Use(storeHasFiles: false).DiskBytes);
    }

    public async Task<bool> RelaunchAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (await StopAsync(id, VideoStop.Relaunched, cancellationToken).ConfigureAwait(false))
        {
            return true;
        }

        if (!File.Exists(VideoQueue.Files(storage.WorkFolder, id).Source))
        {
            return false;
        }

        var found = await db.Items.IgnoreQueryFilters().Where(i => i.Id == id && i.State == MediaState.Failed)
            .ExecuteUpdateAsync(
                i => i.SetProperty(m => m.State, MediaState.Converting).SetProperty(m => m.Progress, 0)
                    .SetProperty(m => m.Failure, (VideoFailure?)null).SetProperty(m => m.FailedAt, (DateTimeOffset?)null),
                cancellationToken).ConfigureAwait(false);
        if (found == 0)
        {
            return false;
        }

        queue.Enqueue(id);
        return true;
    }

    public async Task<bool> CancelAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (await StopAsync(id, VideoStop.Cancelled, cancellationToken).ConfigureAwait(false))
        {
            return true;
        }

        var now = clock.GetUtcNow();
        var cancelled = await db.Items.IgnoreQueryFilters().Where(i => i.Id == id && i.State == MediaState.Converting)
            .ExecuteUpdateAsync(
                i => i.SetProperty(m => m.State, MediaState.Failed).SetProperty(m => m.Failure, VideoFailure.Cancelled).SetProperty(m => m.FailedAt, now),
                cancellationToken).ConfigureAwait(false) > 0;
        if (cancelled)
        {
            // Its turn may have come meanwhile.
            queue.Leave(id);
            queue.Stop(id, VideoStop.Cancelled);
        }

        return cancelled;
    }

    public Task<long> CleanAsync(CancellationToken cancellationToken = default) => files.CleanAsync(WorkFiles.Settling, cancellationToken);

    /// <summary>Waits a little for the conversion to be over, so that the page read next no longer shows it as it was.</summary>
    private async Task<bool> StopAsync(Guid id, VideoStop why, CancellationToken cancellationToken)
    {
        var before = queue.Running;
        if (!queue.Stop(id, why))
        {
            return false;
        }

        for (var tries = 0; tries < 50 && queue.Running is { } now && now.Id == id && now.StartedAt == before?.StartedAt; tries++)
        {
            await Task.Delay(100, cancellationToken).ConfigureAwait(false);
        }

        return true;
    }

    private VideoConversion Row(MediaItem item, RunningVideo? running, DateTimeOffset now)
    {
        var (state, since) = item.State == MediaState.Failed ? (ConversionState.Failed, item.FailedAt!.Value)
            : running?.Id != item.Id ? (ConversionState.Waiting, queue.WaitingSince(item.Id) ?? item.CreatedAt)
            : (now - running.AdvancedAt >= IVideoConversions.StuckAfter ? ConversionState.Stuck : ConversionState.Running, running.AdvancedAt);
        TimeSpan? left = state == ConversionState.Running && item.Progress >= 5
            ? (now - running!.StartedAt) * ((100 - item.Progress) / (double)item.Progress)
            : null;
        return new VideoConversion(
            item.Id, item.OrganizationId, item.Duration ?? 0, item.SourceSize ?? 0, state, item.Progress, since, left,
            state == ConversionState.Failed ? (ConversionFailure?)item.Failure : null,
            state != ConversionState.Failed || File.Exists(VideoQueue.Files(storage.WorkFolder, item.Id).Source));
    }
}
