using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Channels;

namespace Linkivi.Media.Videos;

/// <summary>Why a conversion is stopped before its end: what happens to the video depends on it.</summary>
internal enum VideoStop
{
    /// <summary>The person deleted the video: its files go.</summary>
    Deleted,

    /// <summary>« Annuler » in the console: failed, may be started again (administration.md, rule 30).</summary>
    Cancelled,

    /// <summary>« Relancer » in the console: back at the end of the queue.</summary>
    Relaunched,

    /// <summary>It no longer moved: set aside so that the others go on (administration.md, rule 30).</summary>
    Stuck,
}

/// <summary>The conversion under way: <paramref name="AdvancedAt"/> is the last time it moved forward.</summary>
internal sealed record RunningVideo(Guid Id, DateTimeOffset StartedAt, DateTimeOffset AdvancedAt);

/// <summary>The videos waiting for their conversion, one at a time (ADR 0012); a deleted video stops its own.</summary>
internal sealed class VideoQueue(TimeProvider clock)
{
    private readonly Channel<Place> line = Channel.CreateUnbounded<Place>();
    private readonly ConcurrentDictionary<Guid, Place> waiting = new();
    private readonly Lock gate = new();
    private RunningVideo? running;
    private CancellationTokenSource? stopping;
    private VideoStop? asked;

    public RunningVideo? Running
    {
        get
        {
            lock (gate)
            {
                return running;
            }
        }
    }

    public void Enqueue(Guid mediaId)
    {
        var place = new Place(mediaId, clock.GetUtcNow());
        waiting[mediaId] = place;
        line.Writer.TryWrite(place);
    }

    /// <summary>The videos to convert, in turn; a place given up, or taken again further back, is skipped.</summary>
    public async IAsyncEnumerable<Guid> NextAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var place in line.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
        {
            if (waiting.TryRemove(new KeyValuePair<Guid, Place>(place.Id, place)))
            {
                yield return place.Id;
            }
        }
    }

    /// <summary>« Annuler » a waiting video: it gives up its place.</summary>
    public void Leave(Guid mediaId) => waiting.TryRemove(mediaId, out _);

    /// <summary>Since when the video waits; null when this server never queued it.</summary>
    public DateTimeOffset? WaitingSince(Guid mediaId) => waiting.TryGetValue(mediaId, out var place) ? place.Since : null;

    /// <summary>The token of a conversion that starts; <see cref="Stop"/> stops it.</summary>
    public CancellationTokenSource Start(Guid mediaId, CancellationToken stoppingToken)
    {
        var now = clock.GetUtcNow();
        var source = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        lock (gate)
        {
            running = new RunningVideo(mediaId, now, now);
            stopping = source;
            asked = null;
        }

        return source;
    }

    /// <summary>The conversion under way moved forward.</summary>
    public void Advance()
    {
        lock (gate)
        {
            running = running is null ? null : running with { AdvancedAt = clock.GetUtcNow() };
        }
    }

    /// <summary>The conversion succeeded and may no longer be stopped; false when it just was.</summary>
    public bool Complete()
    {
        lock (gate)
        {
            if (asked is not null)
            {
                return false;
            }

            stopping = null;
            return true;
        }
    }

    public void Finish()
    {
        lock (gate)
        {
            running = null;
            stopping = null;
        }
    }

    /// <summary>Why the conversion under way was stopped, if it was.</summary>
    public VideoStop? Asked
    {
        get
        {
            lock (gate)
            {
                return asked;
            }
        }
    }

    /// <summary>Stops the conversion of this video; false when it is not the one under way.</summary>
    public bool Stop(Guid mediaId, VideoStop why)
    {
        CancellationTokenSource source;
        lock (gate)
        {
            if (running?.Id != mediaId || stopping is null)
            {
                return false;
            }

            asked ??= why;
            source = stopping;
        }

        try
        {
            source.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Finished meanwhile.
        }

        return true;
    }

    public void Cancel(Guid mediaId) => Stop(mediaId, VideoStop.Deleted);

    /// <summary>The source of a video waiting in <paramref name="workFolder"/>, and its converted file.</summary>
    public static (string Source, string Target) Files(string workFolder, Guid mediaId) =>
        (Path.Combine(workFolder, $"{mediaId:N}.source"), Path.Combine(workFolder, $"{mediaId:N}.mp4"));

    /// <summary>Deletes what the work folder holds of a video.</summary>
    public static void Clean(string workFolder, Guid mediaId)
    {
        var (source, target) = Files(workFolder, mediaId);
        File.Delete(source);
        File.Delete(target);
    }

    /// <summary>A place in the line; compared by reference, so that a video has one only.</summary>
    private sealed class Place(Guid id, DateTimeOffset since)
    {
        public Guid Id { get; } = id;

        public DateTimeOffset Since { get; } = since;
    }
}
