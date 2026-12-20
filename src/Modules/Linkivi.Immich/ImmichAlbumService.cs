using Linkivi.Accounts.Contracts;
using Linkivi.Immich.Contracts;
using Linkivi.Media.Contracts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Immich;

/// <summary>
/// The albums of the organization's Immich server (medias.md, rule 24; ADR 0039): every member browses them, editors and above copy an item
/// into the library. A key refused marks the server « À reconnecter » until it is connected again.
/// </summary>
internal sealed class ImmichAlbumService(
    ImmichDbContext db, ISignedInPerson person, IImmichServer server, IDataProtectionProvider protection, IMediaLibrary library, TimeProvider clock)
    : IImmichAlbums
{
    private readonly IDataProtector keys = protection.CreateProtector(ImmichAccountService.KeyPurpose);

    public async Task<ImmichAlbumList> ListAsync(CancellationToken cancellationToken = default)
    {
        if (await ServerAsync(cancellationToken).ConfigureAwait(false) is not (var address, var key, ImmichReach.Ready))
        {
            return new ImmichAlbumList(await ReachAsync(cancellationToken).ConfigureAwait(false), []);
        }

        var heard = await server.AlbumsAsync(address, key, cancellationToken).ConfigureAwait(false);
        return new ImmichAlbumList(await HeardAsync(heard.Hearing, cancellationToken).ConfigureAwait(false),
            heard.Value?.OrderByDescending(a => a.ChangedAt).ToList() ?? []);
    }

    public async Task<ImmichAlbumPage> OpenAsync(string albumId, ImmichItemKind? kind, int count, CancellationToken cancellationToken = default)
    {
        if (await ServerAsync(cancellationToken).ConfigureAwait(false) is not (var address, var key, ImmichReach.Ready))
        {
            return new ImmichAlbumPage(await ReachAsync(cancellationToken).ConfigureAwait(false), null, [], false);
        }

        if (!Guid.TryParse(albumId, out var id))
        {
            return new ImmichAlbumPage(ImmichReach.Ready, null, [], false);
        }

        var album = await server.AlbumAsync(address, key, id, cancellationToken).ConfigureAwait(false);
        if (album.Hearing != Hearing.Ok)
        {
            return new ImmichAlbumPage(await HeardAsync(album.Hearing, cancellationToken).ConfigureAwait(false), null, [], false);
        }

        var size = Math.Clamp(count, 1, 1000);
        var items = await server.ItemsAsync(address, key, id, kind, size + 1, cancellationToken).ConfigureAwait(false);
        var found = items.Value ?? [];
        return new ImmichAlbumPage(await HeardAsync(items.Hearing, cancellationToken).ConfigureAwait(false), album.Value, found.Take(size).ToList(), found.Count > size);
    }

    public async Task<ImmichFile?> ShowAsync(string itemId, ImmichShown shown, string? range, CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(itemId, out var id) || await ServerAsync(cancellationToken).ConfigureAwait(false) is not (var address, var key, ImmichReach.Ready))
        {
            return null;
        }

        var wanted = shown switch { ImmichShown.Preview => ImmichWanted.Preview, ImmichShown.Video => ImmichWanted.Video, _ => ImmichWanted.Thumbnail };
        var heard = await server.FileAsync(address, key, id, wanted, range, cancellationToken).ConfigureAwait(false);
        await HeardAsync(heard.Hearing, cancellationToken).ConfigureAwait(false);
        return heard.Value;
    }

    public async Task<ImmichCopy> CopyAsync(string itemId, CancellationToken cancellationToken = default)
    {
        if (person.Organization?.CanEdit != true)
        {
            throw new UnauthorizedAccessException("Only editors and above copy into the library.");
        }

        if (await ServerAsync(cancellationToken).ConfigureAwait(false) is not (var address, var key, ImmichReach.Ready))
        {
            return new ImmichCopy(await ReachAsync(cancellationToken).ConfigureAwait(false), null);
        }

        if (!Guid.TryParse(itemId, out var id))
        {
            return new ImmichCopy(ImmichReach.Ready, null, Refused: true);
        }

        var item = await server.ItemAsync(address, key, id, cancellationToken).ConfigureAwait(false);
        if (item.Value is not { } found)
        {
            return new ImmichCopy(await HeardAsync(item.Hearing, cancellationToken).ConfigureAwait(false), null, Refused: item.Hearing == Hearing.Missing);
        }

        var video = found.Kind == ImmichItemKind.Video;
        var file = await server.FileAsync(address, key, id, video ? ImmichWanted.Original : ImmichWanted.Full, null, cancellationToken).ConfigureAwait(false);
        if (file.Value is not { } content)
        {
            return new ImmichCopy(await HeardAsync(file.Hearing, cancellationToken).ConfigureAwait(false), null, Refused: file.Hearing == Hearing.Missing);
        }

        await using (content.ConfigureAwait(false))
        {
            return await ImmichCopier.ImportAsync(library, found, content, video, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>The address and the key of the server; null without a server; Lost while it is « À reconnecter ».</summary>
    private async Task<(Uri Address, string Key, ImmichReach Reach)?> ServerAsync(CancellationToken cancellationToken)
    {
        if (person.Organization is null || await db.Accounts.AsNoTracking().SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) is not { } account)
        {
            return null;
        }

        if (account.LostAt is not null || ImmichAddress.Check(account.Address) is not { } address)
        {
            return (new Uri("https://immich.invalid"), "", ImmichReach.Lost);
        }

        try
        {
            return (address, keys.Unprotect(account.ApiKey), ImmichReach.Ready);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return (address, "", ImmichReach.Lost);
        }
    }

    private async Task<ImmichReach> ReachAsync(CancellationToken cancellationToken) =>
        await ServerAsync(cancellationToken).ConfigureAwait(false) is { } found ? found.Reach : ImmichReach.NoServer;

    /// <summary>What a hearing means for the page; a refused key marks the server « À reconnecter ».</summary>
    private async Task<ImmichReach> HeardAsync(Hearing hearing, CancellationToken cancellationToken)
    {
        if (hearing == Hearing.Refused)
        {
            if (await db.Accounts.SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) is { LostAt: null } account)
            {
                account.LostAt = clock.GetUtcNow();
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }

            return ImmichReach.Lost;
        }

        return hearing == Hearing.Down ? ImmichReach.Down : ImmichReach.Ready;
    }
}
