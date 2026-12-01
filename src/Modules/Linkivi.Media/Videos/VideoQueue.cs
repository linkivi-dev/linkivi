using System.Collections.Concurrent;
using System.Threading.Channels;

namespace Linkivi.Media.Videos;

/// <summary>The videos waiting for their conversion, one at a time (ADR 0012); a deleted video stops its own.</summary>
internal sealed class VideoQueue
{
    private readonly Channel<Guid> waiting = Channel.CreateUnbounded<Guid>();
    private readonly ConcurrentDictionary<Guid, CancellationTokenSource> running = new();

    public ChannelReader<Guid> Reader => waiting.Reader;

    public void Enqueue(Guid mediaId) => waiting.Writer.TryWrite(mediaId);

    /// <summary>The token of a conversion that starts; <see cref="Cancel"/> stops it.</summary>
    public CancellationTokenSource Start(Guid mediaId, CancellationToken stopping)
    {
        var source = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        running[mediaId] = source;
        return source;
    }

    public void Finish(Guid mediaId)
    {
        if (running.TryRemove(mediaId, out var source))
        {
            source.Dispose();
        }
    }

    public void Cancel(Guid mediaId)
    {
        if (running.TryGetValue(mediaId, out var source))
        {
            try
            {
                source.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // Finished meanwhile.
            }
        }
    }

    /// <summary>The source of a video waiting in <paramref name="workFolder"/>, and its converted file.</summary>
    public static (string Source, string Target) Files(string workFolder, Guid mediaId) =>
        (Path.Combine(workFolder, $"{mediaId:N}.source"), Path.Combine(workFolder, $"{mediaId:N}.mp4"));
}
