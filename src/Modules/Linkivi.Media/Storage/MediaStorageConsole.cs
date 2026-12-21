using Linkivi.Media.Contracts;
using Linkivi.Media.Storage.Objects;

namespace Linkivi.Media.Storage;

/// <summary>What Console › Intégrations asks of the storage (administration.md, rules 24 to 27).</summary>
internal sealed class MediaStorageConsole(IObjectStores stores, ObjectStoreHolder holder, MediaMove move) : IMediaStorageConsole
{
    public Task<ObjectStoreCheck> TestAsync(ObjectStoreKeys keys, CancellationToken cancellationToken = default) => stores.CheckAsync(keys, cancellationToken);

    public Task<bool> PrepareAsync(ObjectStoreKeys keys, CancellationToken cancellationToken = default) => stores.PrepareAsync(keys, cancellationToken);

    public void Reload() => holder.Reload();

    public async Task<MediaStorageUse> UseAsync(CancellationToken cancellationToken = default)
    {
        bool hasFiles;
        try
        {
            hasFiles = await holder.CurrentAsync().ConfigureAwait(false) is { } store && await store.AnyAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            // The store does not answer: « Débrancher » stays refused rather than leaving files behind.
            hasFiles = true;
        }

        return move.Use(hasFiles);
    }

    public async Task StartMoveAsync(CancellationToken cancellationToken = default)
    {
        if (await holder.CurrentAsync().ConfigureAwait(false) is not null)
        {
            move.Start();
        }
    }

    public Task PauseMoveAsync(CancellationToken cancellationToken = default)
    {
        move.Pause();
        return Task.CompletedTask;
    }
}
