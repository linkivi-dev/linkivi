using Linkivi.Integrations.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace Linkivi.Media.Storage.Objects;

/// <summary>The bucket the console plugged, read once and again after each change in the console (ADR 0041); null for the disk.</summary>
internal sealed class ObjectStoreHolder(IServiceScopeFactory scopes, IObjectStores stores)
{
    private readonly Lock gate = new();
    private Task<IObjectStore?>? current;

    public Task<IObjectStore?> CurrentAsync()
    {
        lock (gate)
        {
            return current ??= LoadAsync();
        }
    }

    public void Reload()
    {
        lock (gate)
        {
            current = null;
        }
    }

    private async Task<IObjectStore?> LoadAsync()
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var keys = await scope.ServiceProvider.GetRequiredService<IMediaStoreKeys>().GetAsync().ConfigureAwait(false);
            return keys is null ? null : stores.Open(keys);
        }
        catch
        {
            Reload();
            throw;
        }
    }
}
