using System.Text.Json;
using Linkivi.Media.Contracts;
using Linkivi.Media.Storage.Objects;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Linkivi.Media.Storage;

/// <summary>
/// Moves the files left on the disk to the object store, in the background, one after the other (administration.md, rule 27; ADR 0041).
/// A file leaves the disk only once the store holds it whole; screens keep reading it meanwhile. Where the move stands is kept in
/// « .move.json » next to the files, so that a restarted server goes on.
/// </summary>
internal sealed partial class MediaMove(DiskMediaStorage disk, ObjectStoreHolder holder, ILogger<MediaMove> logger) : BackgroundService
{
    private static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(1);
    private readonly SemaphoreSlim wake = new(0);
    private readonly Lock gate = new();

    private string StateFile => Path.Combine(disk.Root, ".move.json");

    public MediaStorageUse Use(bool storeHasFiles)
    {
        var (files, bytes) = Count(DiskFiles());
        var state = Read();
        return new MediaStorageUse(files, bytes, state.State, Math.Max(0, state.ToMove - files), state.ToMove, Math.Max(0, state.BytesToMove - bytes),
            state.BytesToMove, storeHasFiles);
    }

    public void Start()
    {
        lock (gate)
        {
            var state = Read();
            var (files, bytes) = Count(DiskFiles());
            Write(state.State == MediaMoveState.Paused ? state with { State = MediaMoveState.Running } : new MoveFile(MediaMoveState.Running, files, bytes));
        }

        wake.Release();
    }

    public void Pause()
    {
        lock (gate)
        {
            if (Read() is { State: MediaMoveState.Running } state)
            {
                Write(state with { State = MediaMoveState.Paused });
            }
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var failed = false;
            if (Read().State == MediaMoveState.Running && await StoreAsync().ConfigureAwait(false) is { } store)
            {
                failed = await MoveAllAsync(store, stoppingToken).ConfigureAwait(false);
            }

            await wake.WaitAsync(failed ? RetryAfter : Timeout.InfiniteTimeSpan, stoppingToken).ConfigureAwait(false);
        }
    }

    /// <summary>True when a file could not be moved: tried again a minute later.</summary>
    private async Task<bool> MoveAllAsync(IObjectStore store, CancellationToken cancellationToken)
    {
        var failed = false;
        foreach (var path in DiskFiles().ToList())
        {
            if (Read().State != MediaMoveState.Running)
            {
                return false;
            }

            try
            {
                await MoveAsync(store, path, cancellationToken).ConfigureAwait(false);
            }
            catch (IOException error)
            {
                failed = true;
                LogFailed(error, Path.GetFileName(path));
            }
        }

        lock (gate)
        {
            if (!failed && Read() is { State: MediaMoveState.Running } state && !DiskFiles().Any())
            {
                Write(state with { State = MediaMoveState.Done });
                LogDone(state.ToMove);
            }
        }

        return failed;
    }

    private async Task MoveAsync(IObjectStore store, string path, CancellationToken cancellationToken)
    {
        var key = Path.GetRelativePath(disk.Root, path).Replace('\\', '/');
        long length;
        try
        {
            await using var content = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 81920, useAsync: true);
            length = content.Length;
            await store.PutAsync(key, content, RoutedMediaStorage.ContentTypeOf(key), cancellationToken).ConfigureAwait(false);
        }
        catch (FileNotFoundException)
        {
            return;
        }

        if (await store.SizeAsync(key, cancellationToken).ConfigureAwait(false) != length)
        {
            throw new IOException("The object store does not hold the whole file.");
        }

        if (File.Exists(path))
        {
            File.Delete(path);
        }
        else
        {
            // Deleted while it was sent: the copy goes too.
            await store.DeleteAsync(key, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<IObjectStore?> StoreAsync()
    {
        try
        {
            return await holder.CurrentAsync().ConfigureAwait(false);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            LogFailed(error, "keys");
            return null;
        }
    }

    /// <summary>The files of the media on the disk: the folders of the organizations, without the work and the fake store.</summary>
    private IEnumerable<string> DiskFiles() => !Directory.Exists(disk.Root)
        ? []
        : Directory.EnumerateDirectories(disk.Root).Where(d => !Path.GetFileName(d).StartsWith('.'))
            .SelectMany(d => Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories))
            .Where(f => !f.EndsWith(".part", StringComparison.Ordinal));

    private static (int Files, long Bytes) Count(IEnumerable<string> files)
    {
        var (count, bytes) = (0, 0L);
        foreach (var file in files)
        {
            count++;
            bytes += new FileInfo(file).Length;
        }

        return (count, bytes);
    }

    private MoveFile Read()
    {
        try
        {
            return File.Exists(StateFile) ? JsonSerializer.Deserialize<MoveFile>(File.ReadAllText(StateFile)) ?? MoveFile.None : MoveFile.None;
        }
        catch (Exception error) when (error is IOException or JsonException)
        {
            return MoveFile.None;
        }
    }

    private void Write(MoveFile state)
    {
        Directory.CreateDirectory(disk.Root);
        File.WriteAllText(StateFile, JsonSerializer.Serialize(state));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "A file of the media could not be moved to the object store: {File}. Tried again in a minute.")]
    private partial void LogFailed(Exception error, string file);

    [LoggerMessage(Level = LogLevel.Information, Message = "The media are moved to the object store ({Files} files).")]
    private partial void LogDone(int files);

    private sealed record MoveFile(MediaMoveState State, int ToMove, long BytesToMove)
    {
        public static readonly MoveFile None = new(MediaMoveState.None, 0, 0);
    }
}
