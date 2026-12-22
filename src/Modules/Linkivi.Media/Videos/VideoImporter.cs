using Linkivi.Media.Contracts;
using Linkivi.Media.Storage;
using Microsoft.Extensions.Logging;

namespace Linkivi.Media.Videos;

/// <summary>
/// Takes an imported video (spec medias.md, rule 11): kept in the work folder, read once to refuse
/// what is not a video, lasts more than two hours or goes over the offer (rule 10 bis), then left to <see cref="VideoWorker"/>.
/// </summary>
internal sealed partial class VideoImporter(MediaDbContext db, MediaAccess access, IMediaStorage storage, IVideoConverter converter, VideoQueue queue, IImportRules rules, TimeProvider clock, ILogger<VideoImporter> logger)
{
    public async Task<ImportedFile> ImportAsync(UploadedFile file, string format, ReadOnlyMemory<byte> head, Stream rest, bool attached, CancellationToken cancellationToken)
    {
        if (await rules.RefusedAsync(video: true, file.Length, 0, cancellationToken).ConfigureAwait(false) is { } early)
        {
            return new ImportedFile(file.FileName, early, null, file.Length);
        }

        var id = Guid.CreateVersion7();
        var (source, _) = VideoQueue.Files(storage.WorkFolder, id);
        try
        {
            await using (var copy = new FileStream(source, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await copy.WriteAsync(head, cancellationToken).ConfigureAwait(false);
                await rest.CopyToAsync(copy, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (IOException)
        {
            File.Delete(source);
            return new ImportedFile(file.FileName, ImportRefusal.StorageFailed);
        }
        catch (OperationCanceledException)
        {
            File.Delete(source);
            throw;
        }

        VideoProbe? probe;
        try
        {
            probe = await converter.ProbeAsync(source, cancellationToken).ConfigureAwait(false);
        }
        catch (VideoConversionException error)
        {
            File.Delete(source);
            LogUnreadable(logger, error, file.FileName);
            return new ImportedFile(file.FileName, ImportRefusal.VideosUnavailable);
        }
        catch (OperationCanceledException)
        {
            File.Delete(source);
            throw;
        }

        var refusal = probe is null ? ImportRefusal.Unreadable : probe.Duration > ImportLimits.MaxVideoSeconds ? ImportRefusal.TooLong
            : await rules.RefusedAsync(video: true, file.Length, probe.Duration, cancellationToken).ConfigureAwait(false);
        if (refusal is not null || probe is null)
        {
            File.Delete(source);
            return new ImportedFile(file.FileName, refusal, null, file.Length, probe?.Duration ?? 0);
        }

        db.Items.Add(new MediaItem
        {
            Id = id,
            Name = MediaService.NameOf(file.FileName),
            Kind = MediaKind.Video,
            State = MediaState.Converting,
            ContentType = "video/mp4",
            Extension = ".mp4",
            Width = probe.Width,
            Height = probe.Height,
            Duration = probe.Duration,
            HasSound = probe.HasSound,
            SourceFormat = format,
            SourceSize = file.Length,
            CreatedAt = clock.GetUtcNow(),
            CreatedBy = access.AccountId,
            Attached = attached,
        });
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        queue.Enqueue(id);
        return new ImportedFile(file.FileName, null, id);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The video {File} could not be read: is ffmpeg installed and in the PATH of the server?")]
    private static partial void LogUnreadable(ILogger logger, Exception error, string file);
}
