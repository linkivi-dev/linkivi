using System.Collections.Concurrent;

namespace Linkivi.Media.Contracts;

/// <summary>
/// The copies running on this server (medias.md, rule 26): how far the file being copied is, and the way to stop one. In memory only; a restart
/// forgets it and the copy starts again.
/// </summary>
public sealed class LibraryCopyRuns
{
    private readonly ConcurrentDictionary<Guid, LibraryCopyRun> running = new();

    /// <summary>Marks a copy as running; to dispose once it is over.</summary>
    public LibraryCopyRun Begin(Guid id, CancellationToken stopping)
    {
        var run = new LibraryCopyRun(CancellationTokenSource.CreateLinkedTokenSource(stopping), () => running.TryRemove(id, out _));
        running[id] = run;
        return run;
    }

    /// <summary>Asks a running copy to stop: true when it does, and its worker then drops what it brought.</summary>
    public bool Cancel(Guid id) => running.TryGetValue(id, out var run) && run.Cancel();

    public bool Cancelled(Guid id) => running.TryGetValue(id, out var run) && run.Cancelled;

    public int? PercentOf(Guid id) => running.TryGetValue(id, out var run) ? run.Percent : null;

    /// <summary>Where a copy says how far its file is; null when it is not running.</summary>
    public IProgress<double>? ProgressOf(Guid id) => running.GetValueOrDefault(id);
}

/// <summary>One copy running; it reports the share of the file received, from 0 to 1.</summary>
public sealed class LibraryCopyRun : IProgress<double>, IDisposable
{
    private readonly Lock gate = new();
    private readonly CancellationTokenSource source;
    private readonly Action forget;
    private bool ended;

    internal LibraryCopyRun(CancellationTokenSource source, Action forget) => (this.source, this.forget) = (source, forget);

    public CancellationToken Token => source.Token;

    public bool Cancelled { get; private set; }

    public int? Percent { get; private set; }

    public void Report(double value) => Percent = (int)Math.Clamp(Math.Floor(value * 100), 0, 100);

    /// <summary>The copy went to its end: false when it was asked to stop meanwhile. Nothing stops it any more.</summary>
    public bool TryEnd()
    {
        lock (gate)
        {
            ended = true;
            return !Cancelled;
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            ended = true;
        }

        forget();
        source.Dispose();
    }

    internal bool Cancel()
    {
        lock (gate)
        {
            if (ended)
            {
                return false;
            }

            Cancelled = true;
        }

        source.Cancel();
        return true;
    }
}
