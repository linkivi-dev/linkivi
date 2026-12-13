using Linkivi.Canva.Contracts;
using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Canva;

/// <summary>
/// The pages of the exports still running belong to no content yet: kept until the export joins them to its content (ADR 0037). Attached
/// media are never shown in the library, so they have no user to name.
/// </summary>
internal sealed class CanvaMediaUsage(CanvaDbContext db) : IMediaUsage
{
    public Task<IReadOnlyList<string>> UsedByAsync(Guid mediaId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<string>>([]);

    public Task<IReadOnlyList<MediaUser>> UsersAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<MediaUser>>([]);

    public async Task<IReadOnlyList<Guid>> UsedAsync(CancellationToken cancellationToken = default) =>
        (await db.Exports.AsNoTracking().Where(e => e.State == CanvaExportState.Waiting || e.State == CanvaExportState.Running)
            .Select(e => e.Pages).ToListAsync(cancellationToken).ConfigureAwait(false)).SelectMany(p => p).ToList();

    public Task ReplaceAsync(Guid replaced, Guid replacement, CancellationToken cancellationToken = default) => Task.CompletedTask;
}
