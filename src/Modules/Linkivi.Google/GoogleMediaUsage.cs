using Linkivi.Google.Contracts;
using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Google;

/// <summary>
/// The slides of the copies still running belong to no content yet: kept until the copy joins them to its content (ADR 0043). Attached
/// media are never shown in the library, so they have no user to name.
/// </summary>
internal sealed class GoogleMediaUsage(GoogleDbContext db) : IMediaUsage
{
    public Task<IReadOnlyList<string>> UsedByAsync(Guid mediaId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<string>>([]);

    public Task<IReadOnlyList<MediaUser>> UsersAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<MediaUser>>([]);

    public async Task<IReadOnlyList<Guid>> UsedAsync(CancellationToken cancellationToken = default) =>
        (await db.Copies.AsNoTracking().Where(e => e.State == GoogleCopyState.Waiting || e.State == GoogleCopyState.Running)
            .Select(e => e.Slides).ToListAsync(cancellationToken).ConfigureAwait(false)).SelectMany(p => p).ToList();

    public Task ReplaceAsync(Guid replaced, Guid replacement, CancellationToken cancellationToken = default) => Task.CompletedTask;
}
