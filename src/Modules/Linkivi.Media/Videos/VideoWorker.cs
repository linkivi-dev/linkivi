using Linkivi.Media.Images;
using Linkivi.Media.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Linkivi.Media.Videos;

/// <summary>
/// Converts the imported videos in the background (spec medias.md, rule 11): progress saved as it goes,
/// thumbnail at the first second, dimensions and duration read again on the result. Videos left
/// half-converted by a restart start again; the source of a failed one is kept a while, to start it again from the
/// console (administration.md, rule 30). The film of the clip bar is made too; without it the video stays usable (ADR 0018).
/// </summary>
internal sealed partial class VideoWorker(
    VideoQueue queue, IVideoConverter converter, IMediaStorage storage, VideoFilm films, IServiceScopeFactory scopes, TimeProvider clock,
    ILogger<VideoWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await ResumeAsync(stoppingToken).ConfigureAwait(false);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            LogResumeFailed(error);
        }

        await foreach (var id in queue.NextAsync(stoppingToken).ConfigureAwait(false))
        {
            using var run = queue.Start(id, stoppingToken);
            try
            {
                await ConvertAsync(id, run.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
            {
                await StoppedAsync(id, queue.Asked).ConfigureAwait(false);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                LogFailed(error, id);
                await FailAsync(id, VideoFailure.Broken).ConfigureAwait(false);
            }
            finally
            {
                var again = queue.Asked == VideoStop.Relaunched && !stoppingToken.IsCancellationRequested;
                queue.Finish();
                if (again)
                {
                    queue.Enqueue(id);
                }
            }
        }
    }

    private async Task StoppedAsync(Guid id, VideoStop? why)
    {
        switch (why)
        {
            case VideoStop.Relaunched:
                File.Delete(VideoQueue.Files(storage.WorkFolder, id).Target);
                await SetAsync(id, i => i.SetProperty(m => m.Progress, 0), CancellationToken.None).ConfigureAwait(false);
                break;
            case VideoStop.Cancelled:
                await FailAsync(id, VideoFailure.Cancelled).ConfigureAwait(false);
                break;
            case VideoStop.Stuck:
                LogStuck(id);
                await FailAsync(id, VideoFailure.Stuck).ConfigureAwait(false);
                break;
            case VideoStop.Deleted:
                VideoQueue.Clean(storage.WorkFolder, id);
                break;
            default:
                // Nobody asked: a time limit inside the conversion.
                await FailAsync(id, VideoFailure.Broken).ConfigureAwait(false);
                break;
        }
    }

    /// <summary>The half-made file goes, the source stays; both go when the video was deleted meanwhile.</summary>
    private async Task FailAsync(Guid id, VideoFailure why)
    {
        File.Delete(VideoQueue.Files(storage.WorkFolder, id).Target);
        var now = clock.GetUtcNow();
        var kept = await SetAsync(
            id,
            i => i.SetProperty(m => m.State, MediaState.Failed).SetProperty(m => m.Failure, why).SetProperty(m => m.FailedAt, now),
            CancellationToken.None).ConfigureAwait(false);
        if (kept == 0)
        {
            VideoQueue.Clean(storage.WorkFolder, id);
        }
    }

    private async Task ResumeAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
        var waiting = await db.Items.IgnoreQueryFilters().Where(i => i.State == MediaState.Converting)
            .OrderBy(i => i.CreatedAt).Select(i => i.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var id in waiting)
        {
            if (File.Exists(VideoQueue.Files(storage.WorkFolder, id).Source))
            {
                queue.Enqueue(id);
            }
            else
            {
                await FailAsync(id, VideoFailure.Interrupted).ConfigureAwait(false);
            }
        }

        // Files left by an import or a conversion cut short, and no longer written for an hour, are dropped.
        await scope.ServiceProvider.GetRequiredService<WorkFiles>().CleanAsync(TimeSpan.FromHours(1), cancellationToken).ConfigureAwait(false);
    }

    private async Task ConvertAsync(Guid id, CancellationToken cancellationToken)
    {
        var (source, target) = VideoQueue.Files(storage.WorkFolder, id);
        Guid organization;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
            var item = await db.Items.IgnoreQueryFilters().AsNoTracking().Where(i => i.Id == id && i.State == MediaState.Converting)
                .Select(i => new { i.OrganizationId }).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
            if (item is null)
            {
                // Deleted while it waited, or cancelled in the console, which keeps its source.
                if (!await db.Items.IgnoreQueryFilters().AnyAsync(i => i.Id == id, cancellationToken).ConfigureAwait(false))
                {
                    VideoQueue.Clean(storage.WorkFolder, id);
                }

                return;
            }

            organization = item.OrganizationId;
        }

        var probe = await converter.ProbeAsync(source, cancellationToken).ConfigureAwait(false)
            ?? throw new VideoConversionException("The video can no longer be read.");
        var saved = 0;
        var progress = new SynchronousProgress(share =>
        {
            queue.Advance();
            var percent = (int)(share * 100);
            if (percent > saved && percent < 100)
            {
                saved = percent;
                SetAsync(id, i => i.SetProperty(m => m.Progress, percent), cancellationToken).GetAwaiter().GetResult();
            }
        });
        await converter.ConvertAsync(source, target, probe, progress, cancellationToken).ConfigureAwait(false);
        queue.Advance();
        var result = await converter.ProbeAsync(target, cancellationToken).ConfigureAwait(false)
            ?? throw new VideoConversionException("The converted video cannot be read.");
        var picture = await converter.FrameAsync(target, Math.Min(1, result.Duration / 2), cancellationToken).ConfigureAwait(false);
        var thumbnail = ImageInspector.ThumbnailOf(picture) ?? throw new VideoConversionException("The picture of the video cannot be read.");
        var size = new FileInfo(target).Length;

        await storage.WriteAsync(StorageKeys.Thumbnail(organization, id), new MemoryStream(thumbnail), cancellationToken).ConfigureAwait(false);
        try
        {
            await films.MakeAsync(organization, id, target, result.Duration, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            LogFilmFailed(error, id);
        }

        queue.Advance();
        await storage.MoveInAsync(StorageKeys.File(organization, id, ".mp4"), target, cancellationToken).ConfigureAwait(false);
        var updated = !queue.Complete() ? 0 : await SetAsync(
            id,
            i => i.SetProperty(m => m.State, MediaState.Ready).SetProperty(m => m.Progress, 100)
                .SetProperty(m => m.Width, result.Width).SetProperty(m => m.Height, result.Height)
                .SetProperty(m => m.Duration, result.Duration).SetProperty(m => m.HasSound, result.HasSound)
                .SetProperty(m => m.Size, size),
            CancellationToken.None,
            MediaState.Converting).ConfigureAwait(false);
        if (updated == 0)
        {
            // Deleted or cancelled at the last moment.
            await storage.DeleteAsync(StorageKeys.File(organization, id, ".mp4"), CancellationToken.None).ConfigureAwait(false);
            await storage.DeleteAsync(StorageKeys.Thumbnail(organization, id), CancellationToken.None).ConfigureAwait(false);
            await storage.DeleteAsync(StorageKeys.Film(organization, id), CancellationToken.None).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return;
        }

        File.Delete(source);
    }

    private async Task<int> SetAsync(
        Guid id,
        Action<Microsoft.EntityFrameworkCore.Query.UpdateSettersBuilder<MediaItem>> setters,
        CancellationToken cancellationToken,
        MediaState? only = null)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
        return await db.Items.IgnoreQueryFilters().Where(i => i.Id == id && (only == null || i.State == only)).ExecuteUpdateAsync(setters, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Reports on the converter's own thread, in order (Progress&lt;T&gt; would post them later).</summary>
    private sealed class SynchronousProgress(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The conversion of video {MediaId} failed.")]
    private partial void LogFailed(Exception error, Guid mediaId);

    [LoggerMessage(Level = LogLevel.Error, Message = "The conversion of video {MediaId} no longer moved: it is set aside and the next one starts.")]
    private partial void LogStuck(Guid mediaId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The film of video {MediaId} could not be made.")]
    private partial void LogFilmFailed(Exception error, Guid mediaId);

    [LoggerMessage(Level = LogLevel.Error, Message = "The videos waiting for their conversion could not be found again.")]
    private partial void LogResumeFailed(Exception error);
}
