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
/// half-converted by a restart start again. The film of the clip bar is made too; without it the video stays usable (ADR 0018).
/// </summary>
internal sealed partial class VideoWorker(
    VideoQueue queue, IVideoConverter converter, IMediaStorage storage, VideoFilm films, IServiceScopeFactory scopes, ILogger<VideoWorker> logger)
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

        await foreach (var id in queue.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            using var run = queue.Start(id, stoppingToken);
            try
            {
                await ConvertAsync(id, run.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
            {
                Clean(id);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                LogFailed(error, id);
                Clean(id);
                await SetAsync(id, i => i.SetProperty(m => m.State, MediaState.Failed), CancellationToken.None).ConfigureAwait(false);
            }
            finally
            {
                queue.Finish(id);
            }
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
                await SetAsync(id, i => i.SetProperty(m => m.State, MediaState.Failed), cancellationToken).ConfigureAwait(false);
            }
        }

        // Files left by an import or a conversion cut short, and no longer written for an hour, are dropped.
        var kept = waiting.Select(id => id.ToString("N")).ToHashSet();
        var before = DateTime.UtcNow.AddHours(-1);
        foreach (var file in Directory.EnumerateFiles(storage.WorkFolder))
        {
            if (!kept.Contains(Path.GetFileName(file).Split('.')[0]) && File.GetLastWriteTimeUtc(file) < before)
            {
                File.Delete(file);
            }
        }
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
                Clean(id);
                return;
            }

            organization = item.OrganizationId;
        }

        var probe = await converter.ProbeAsync(source, cancellationToken).ConfigureAwait(false)
            ?? throw new VideoConversionException("The video can no longer be read.");
        var saved = 0;
        var progress = new SynchronousProgress(share =>
        {
            var percent = (int)(share * 100);
            if (percent >= saved + 5 && percent < 100)
            {
                saved = percent;
                SetAsync(id, i => i.SetProperty(m => m.Progress, percent), cancellationToken).GetAwaiter().GetResult();
            }
        });
        await converter.ConvertAsync(source, target, probe, progress, cancellationToken).ConfigureAwait(false);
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

        await storage.MoveInAsync(StorageKeys.File(organization, id, ".mp4"), target, cancellationToken).ConfigureAwait(false);
        File.Delete(source);
        var updated = await SetAsync(
            id,
            i => i.SetProperty(m => m.State, MediaState.Ready).SetProperty(m => m.Progress, 100)
                .SetProperty(m => m.Width, result.Width).SetProperty(m => m.Height, result.Height)
                .SetProperty(m => m.Duration, result.Duration).SetProperty(m => m.HasSound, result.HasSound)
                .SetProperty(m => m.Size, size),
            CancellationToken.None).ConfigureAwait(false);
        if (updated == 0)
        {
            await storage.DeleteAsync(StorageKeys.File(organization, id, ".mp4"), CancellationToken.None).ConfigureAwait(false);
            await storage.DeleteAsync(StorageKeys.Thumbnail(organization, id), CancellationToken.None).ConfigureAwait(false);
            await storage.DeleteAsync(StorageKeys.Film(organization, id), CancellationToken.None).ConfigureAwait(false);
        }
    }

    private async Task<int> SetAsync(
        Guid id,
        Action<Microsoft.EntityFrameworkCore.Query.UpdateSettersBuilder<MediaItem>> setters,
        CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
        return await db.Items.IgnoreQueryFilters().Where(i => i.Id == id).ExecuteUpdateAsync(setters, cancellationToken).ConfigureAwait(false);
    }

    private void Clean(Guid id)
    {
        var (source, target) = VideoQueue.Files(storage.WorkFolder, id);
        File.Delete(source);
        File.Delete(target);
    }

    /// <summary>Reports on the converter's own thread, in order (Progress&lt;T&gt; would post them later).</summary>
    private sealed class SynchronousProgress(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The conversion of video {MediaId} failed.")]
    private partial void LogFailed(Exception error, Guid mediaId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The film of video {MediaId} could not be made.")]
    private partial void LogFilmFailed(Exception error, Guid mediaId);

    [LoggerMessage(Level = LogLevel.Error, Message = "The videos waiting for their conversion could not be found again.")]
    private partial void LogResumeFailed(Exception error);
}
