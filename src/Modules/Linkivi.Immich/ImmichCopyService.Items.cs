using Linkivi.Immich.Contracts;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Linkivi.Immich;

/// <summary>The copies of single items for the Image, Vidéo and Diaporama contents (applications.md, rule 134; ADR 0048).</summary>
internal sealed partial class ImmichCopyService
{
    public async Task<(ImmichReach Reach, ImmichItem? Item)> ItemAsync(string itemId, CancellationToken cancellationToken = default)
    {
        if (await access.ReadAsync(cancellationToken).ConfigureAwait(false) is not (var address, var key, ImmichReach.Ready))
        {
            return (await access.ReachAsync(cancellationToken).ConfigureAwait(false), null);
        }

        if (!Guid.TryParse(itemId, out var id))
        {
            return (ImmichReach.Ready, null);
        }

        var item = await server.ItemAsync(address, key, id, cancellationToken).ConfigureAwait(false);
        return (await access.HeardAsync(item.Hearing, cancellationToken).ConfigureAwait(false), item.Value);
    }

    public async Task<ImmichKeepStart> KeepAsync(IReadOnlyCollection<ImmichKeepItem> kept, CancellationToken cancellationToken = default)
    {
        if (person.Organization?.CanEdit != true || person.Account is null)
        {
            throw new UnauthorizedAccessException("Only editors and above copy an item.");
        }

        var copies = new Dictionary<string, Guid>();
        var reach = await access.ReachAsync(cancellationToken).ConfigureAwait(false);
        if (reach != ImmichReach.Ready)
        {
            return new ImmichKeepStart(reach, copies);
        }

        foreach (var (itemId, name, video) in kept.DistinctBy(i => i.ItemId))
        {
            if (await RunningAsync(itemId, cancellationToken).ConfigureAwait(false) is { } running)
            {
                copies[itemId] = running;
                continue;
            }

            var copy = ImmichLibraryCopy.Of(itemId, name, video, person.Account.Id, clock.GetUtcNow());
            copy.Attached = true;
            db.LibraryCopies.Add(copy);
            try
            {
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                items.Enqueue(copy.Id, kept: true);
                copies[itemId] = copy.Id;
            }
            catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // Asked at the same moment by someone else: that copy serves both.
                db.ChangeTracker.Clear();
                if (await RunningAsync(itemId, cancellationToken).ConfigureAwait(false) is { } other)
                {
                    copies[itemId] = other;
                }
            }
        }

        return new ImmichKeepStart(ImmichReach.Ready, copies);
    }

    public async Task<IReadOnlyDictionary<Guid, ImmichKeptItem>> FindKeptAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
    {
        var wanted = ids.Distinct().ToList();
        if (person.Organization is null || wanted.Count == 0)
        {
            return new Dictionary<Guid, ImmichKeptItem>();
        }

        return (await db.LibraryCopies.AsNoTracking().Where(c => c.Attached && wanted.Contains(c.Id)).ToListAsync(cancellationToken).ConfigureAwait(false))
            .ToDictionary(c => c.Id, c => new ImmichKeptItem(c.Id, c.State, c.MediaId, c.Problem, runs.PercentOf(c.Id)));
    }

    private Task<Guid?> RunningAsync(string itemId, CancellationToken cancellationToken) =>
        db.LibraryCopies.Where(c => c.Attached && c.ItemId == itemId && (c.State == ImmichCopyState.Waiting || c.State == ImmichCopyState.Running))
            .Select(c => (Guid?)c.Id).FirstOrDefaultAsync(cancellationToken);
}
