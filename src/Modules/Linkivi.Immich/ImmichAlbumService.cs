using Linkivi.Accounts.Contracts;
using Linkivi.Immich.Contracts;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Linkivi.Immich;

/// <summary>
/// The albums of the organization's Immich server (medias.md, rule 24; ADR 0039): every member browses them, editors and above copy an item
/// into the library. A key refused marks the server « À reconnecter » until it is connected again.
/// </summary>
internal sealed class ImmichAlbumService(
    ImmichDbContext db, ISignedInPerson person, IImmichServer server, ImmichKey access, ImmichLibraryCopyQueue queue, TimeProvider clock) : IImmichAlbums
{
    public async Task<ImmichAlbumList> ListAsync(CancellationToken cancellationToken = default)
    {
        if (await access.ReadAsync(cancellationToken).ConfigureAwait(false) is not (var address, var key, ImmichReach.Ready))
        {
            return new ImmichAlbumList(await access.ReachAsync(cancellationToken).ConfigureAwait(false), []);
        }

        var heard = await server.AlbumsAsync(address, key, cancellationToken).ConfigureAwait(false);
        return new ImmichAlbumList(await access.HeardAsync(heard.Hearing, cancellationToken).ConfigureAwait(false),
            heard.Value?.OrderByDescending(a => a.ChangedAt).ToList() ?? []);
    }

    public async Task<ImmichAlbumPage> OpenAsync(string albumId, ImmichItemKind? kind, int count, CancellationToken cancellationToken = default)
    {
        if (await access.ReadAsync(cancellationToken).ConfigureAwait(false) is not (var address, var key, ImmichReach.Ready))
        {
            return new ImmichAlbumPage(await access.ReachAsync(cancellationToken).ConfigureAwait(false), null, [], false);
        }

        if (!Guid.TryParse(albumId, out var id))
        {
            return new ImmichAlbumPage(ImmichReach.Ready, null, [], false);
        }

        var album = await server.AlbumAsync(address, key, id, cancellationToken).ConfigureAwait(false);
        if (album.Hearing != Hearing.Ok)
        {
            return new ImmichAlbumPage(await access.HeardAsync(album.Hearing, cancellationToken).ConfigureAwait(false), null, [], false);
        }

        var size = Math.Clamp(count, 1, 1000);
        var items = await server.ItemsAsync(address, key, id, kind, size + 1, cancellationToken).ConfigureAwait(false);
        var found = items.Value ?? [];
        return new ImmichAlbumPage(await access.HeardAsync(items.Hearing, cancellationToken).ConfigureAwait(false), album.Value, found.Take(size).ToList(), found.Count > size);
    }

    public async Task<ImmichFile?> ShowAsync(string itemId, ImmichShown shown, string? range, CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(itemId, out var id) || await access.ReadAsync(cancellationToken).ConfigureAwait(false) is not (var address, var key, ImmichReach.Ready))
        {
            return null;
        }

        var wanted = shown switch { ImmichShown.Preview => ImmichWanted.Preview, ImmichShown.Video => ImmichWanted.Video, _ => ImmichWanted.Thumbnail };
        var heard = await server.FileAsync(address, key, id, wanted, range, cancellationToken).ConfigureAwait(false);
        await access.HeardAsync(heard.Hearing, cancellationToken).ConfigureAwait(false);
        return heard.Value;
    }

    public async Task<ImmichLibraryStart> CopyAsync(string itemId, CancellationToken cancellationToken = default)
    {
        if (person.Organization?.CanEdit != true || person.Account is null)
        {
            throw new UnauthorizedAccessException("Only editors and above copy into the library.");
        }

        if (await access.ReadAsync(cancellationToken).ConfigureAwait(false) is not (var address, var key, ImmichReach.Ready))
        {
            return new ImmichLibraryStart(await access.ReachAsync(cancellationToken).ConfigureAwait(false));
        }

        if (!Guid.TryParse(itemId, out var id))
        {
            return new ImmichLibraryStart(ImmichReach.Ready, Gone: true);
        }

        var item = await server.ItemAsync(address, key, id, cancellationToken).ConfigureAwait(false);
        if (item.Value is not { } found)
        {
            return new ImmichLibraryStart(await access.HeardAsync(item.Hearing, cancellationToken).ConfigureAwait(false), Gone: item.Hearing == Hearing.Missing);
        }

        var name = string.IsNullOrWhiteSpace(found.FileName) ? "Immich" : found.FileName;
        var copy = new ImmichLibraryCopy
        {
            Id = Guid.CreateVersion7(),
            ItemId = found.Id,
            Name = name.Length > ImmichLibraryCopy.NameMaxLength ? name[..ImmichLibraryCopy.NameMaxLength] : name,
            Video = found.Kind == ImmichItemKind.Video,
            State = ImmichCopyState.Waiting,
            RequestedAt = clock.GetUtcNow(),
            RequestedBy = person.Account.Id,
        };
        db.LibraryCopies.Add(copy);
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Already being copied: asked twice, it is copied once.
            db.ChangeTracker.Clear();
            return new ImmichLibraryStart(ImmichReach.Ready);
        }

        await ImmichLibraryCopies.ReplaceAsync(db, copy.ItemId, cancellationToken).ConfigureAwait(false);
        queue.Enqueue(copy.Id);
        return new ImmichLibraryStart(ImmichReach.Ready);
    }
}
