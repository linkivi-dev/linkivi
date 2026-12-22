using Linkivi.Google.Contracts;
using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Google;

/// <summary>
/// The slides of the copies still running belong to no content yet: kept until the copy joins them to its content (ADR 0043); a file of Google Drive waits for
/// the others of its content, so its copy is kept a day more. Attached
/// media are never shown in the library, so they have no user to name.
/// </summary>
internal sealed class GoogleMediaUsage(GoogleDbContext db, TimeProvider clock) : IMediaUsage
{
    private static readonly TimeSpan Joining = IGoogleFiles.KeptFor + TimeSpan.FromHours(1);

    public Task<IReadOnlyList<string>> UsedByAsync(Guid mediaId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<string>>([]);

    public Task<IReadOnlyList<MediaUser>> UsersAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<MediaUser>>([]);

    public async Task<IReadOnlyList<Guid>> UsedAsync(CancellationToken cancellationToken = default)
    {
        var recent = clock.GetUtcNow() - Joining;
        return (await db.Copies.AsNoTracking()
            .Where(e => !e.ToLibrary)
            .Where(e => e.State == GoogleCopyState.Waiting || e.State == GoogleCopyState.Running || (e.Kind == GoogleFileKind.Drive && e.State == GoogleCopyState.Done && e.CopiedAt > recent))
            .Select(e => e.Slides).ToListAsync(cancellationToken).ConfigureAwait(false)).SelectMany(p => p).ToList();
    }

    public Task ReplaceAsync(Guid replaced, Guid replacement, CancellationToken cancellationToken = default) => Task.CompletedTask;
}
