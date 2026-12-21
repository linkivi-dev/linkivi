using Linkivi.Media.Storage.Objects;
using Microsoft.AspNetCore.StaticFiles;

namespace Linkivi.Media.Storage;

/// <summary>
/// The disk, and the object store once the console plugged one (ADR 0041): new files go to the store; a file is read on the disk first,
/// where it stays until it is moved (rule 27), then in the store.
/// </summary>
internal sealed class RoutedMediaStorage(DiskMediaStorage disk, ObjectStoreHolder holder) : IMediaStorage
{
    private static readonly FileExtensionContentTypeProvider Types = new();

    public string WorkFolder => disk.WorkFolder;

    public static string ContentTypeOf(string key) => Types.TryGetContentType(key, out var type) ? type : "application/octet-stream";

    public async Task WriteAsync(string key, Stream content, CancellationToken cancellationToken = default)
    {
        if (await holder.CurrentAsync().ConfigureAwait(false) is { } store)
        {
            await store.PutAsync(key, content, ContentTypeOf(key), cancellationToken).ConfigureAwait(false);
            return;
        }

        await disk.WriteAsync(key, content, cancellationToken).ConfigureAwait(false);
    }

    public async Task MoveInAsync(string key, string file, CancellationToken cancellationToken = default)
    {
        if (await holder.CurrentAsync().ConfigureAwait(false) is { } store)
        {
            await using (var content = File.OpenRead(file))
            {
                await store.PutAsync(key, content, ContentTypeOf(key), cancellationToken).ConfigureAwait(false);
            }

            File.Delete(file);
            return;
        }

        disk.MoveIn(key, file);
    }

    public async Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken = default) =>
        disk.OpenRead(key) ?? (await holder.CurrentAsync().ConfigureAwait(false) is { } store
            ? await store.OpenAsync(key, cancellationToken).ConfigureAwait(false)
            : null);

    public async Task<Uri?> LinkAsync(string key, string contentType, string? downloadName = null, CancellationToken cancellationToken = default) =>
        disk.LocalFile(key) is null && await holder.CurrentAsync().ConfigureAwait(false) is { } store
            ? await store.LinkAsync(key, contentType, downloadName, cancellationToken).ConfigureAwait(false)
            : null;

    public async Task DeleteAsync(string key, CancellationToken cancellationToken = default)
    {
        disk.Delete(key);
        if (await holder.CurrentAsync().ConfigureAwait(false) is { } store)
        {
            await store.DeleteAsync(key, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task DeleteOrganizationAsync(Guid organizationId, CancellationToken cancellationToken = default)
    {
        disk.DeleteOrganization(organizationId);
        if (await holder.CurrentAsync().ConfigureAwait(false) is { } store)
        {
            await store.DeleteAllAsync($"{organizationId:N}/", cancellationToken).ConfigureAwait(false);
        }
    }

    public string? LocalFile(string key) => disk.LocalFile(key);
}
