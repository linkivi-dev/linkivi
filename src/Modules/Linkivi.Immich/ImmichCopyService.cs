using System.Collections.Concurrent;
using Linkivi.Accounts.Contracts;
using Linkivi.Immich.Contracts;
using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Immich;

/// <summary>The copies of the albums and of single items kept with the contents of the organization (applications.md, rules 109 to 117 and 134; ADR 0039 and 0048).</summary>
internal sealed partial class ImmichCopyService(
    ImmichDbContext db, ISignedInPerson person, IImmichServer server, ImmichKey access, ImmichCopyQueue queue, ImmichLibraryCopyQueue items, LibraryCopyRuns runs, ImmichChecks checks, TimeProvider clock)
    : IImmichCopies
{
    public async Task<ImmichCopyStart> StartAsync(string albumId, int count, IReadOnlyList<ImmichCopiedItem> kept, CancellationToken cancellationToken = default)
    {
        if (person.Organization?.CanEdit != true || person.Account is null)
        {
            throw new UnauthorizedAccessException("Only editors and above copy an album.");
        }

        if (await access.ReadAsync(cancellationToken).ConfigureAwait(false) is not (var address, var key, ImmichReach.Ready))
        {
            return new ImmichCopyStart(await access.ReachAsync(cancellationToken).ConfigureAwait(false), null, null);
        }

        if (!Guid.TryParse(albumId, out var id))
        {
            return new ImmichCopyStart(ImmichReach.Ready, null, null, ImmichCopyProblem.AlbumGone);
        }

        var album = await server.AlbumAsync(address, key, id, cancellationToken).ConfigureAwait(false);
        if (album.Value is not { } found)
        {
            var reach = await access.HeardAsync(album.Hearing, cancellationToken).ConfigureAwait(false);
            return new ImmichCopyStart(reach, null, null, album.Hearing == Hearing.Missing ? ImmichCopyProblem.AlbumGone : ImmichCopyProblem.None);
        }

        var copy = new ImmichCopyJob
        {
            Id = Guid.NewGuid(),
            AlbumId = found.Id,
            AlbumName = Cut(found.Name),
            AlbumChangedAt = found.ChangedAt,
            Count = Math.Clamp(count, 1, IImmichCopies.MaxItems),
            State = ImmichCopyState.Waiting,
            Total = Math.Min(found.Items, Math.Clamp(count, 1, IImmichCopies.MaxItems)),
            Kept = ImmichCopyJob.Write(kept),
            RequestedAt = clock.GetUtcNow(),
            RequestedBy = person.Account.Id,
        };
        db.Copies.Add(copy);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        queue.Enqueue(copy.Id);
        return new ImmichCopyStart(ImmichReach.Ready, copy.Id, found);
    }

    public async Task<IReadOnlyDictionary<Guid, ImmichCopyView>> FindAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
    {
        var wanted = ids.Distinct().ToList();
        if (person.Organization is null || wanted.Count == 0)
        {
            return new Dictionary<Guid, ImmichCopyView>();
        }

        var copies = await db.Copies.AsNoTracking().Where(c => wanted.Contains(c.Id)).ToListAsync(cancellationToken).ConfigureAwait(false);
        return copies.ToDictionary(c => c.Id, c => c.View());
    }

    public async Task<ImmichAlbumCheck?> CheckAsync(string albumId, CancellationToken cancellationToken = default)
    {
        if (person.Organization is not { } organization || !Guid.TryParse(albumId, out var id) || !checks.Due(organization.OrganizationId, id)
            || await access.ReadAsync(cancellationToken).ConfigureAwait(false) is not (var address, var key, ImmichReach.Ready))
        {
            return null;
        }

        var album = await server.AlbumAsync(address, key, id, cancellationToken).ConfigureAwait(false);
        await access.HeardAsync(album.Hearing, cancellationToken).ConfigureAwait(false);
        return album.Hearing switch
        {
            Hearing.Ok => new ImmichAlbumCheck(album.Value),
            Hearing.Missing => new ImmichAlbumCheck(null),
            _ => null,
        };
    }

    private static string Cut(string name) => name.Length > ImmichCopyJob.NameMaxLength ? name[..ImmichCopyJob.NameMaxLength] : name;
}

/// <summary>When each album was last read for « Mise à jour automatique »: at most every 10 minutes (rule 117), forgotten at a restart.</summary>
internal sealed class ImmichChecks(TimeProvider clock)
{
    public static readonly TimeSpan Every = TimeSpan.FromMinutes(10);

    private readonly ConcurrentDictionary<(Guid, Guid), DateTimeOffset> read = new();

    /// <summary>Whether the album may be read now; if so, it counts as read.</summary>
    public bool Due(Guid organization, Guid album)
    {
        var now = clock.GetUtcNow();
        if (read.TryGetValue((organization, album), out var last) && now - last < Every)
        {
            return false;
        }

        read[(organization, album)] = now;
        return true;
    }

    /// <summary>Every album may be read again, as after a restart.</summary>
    public void Forget() => read.Clear();
}
