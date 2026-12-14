using Linkivi.Accounts.Contracts;
using Linkivi.Canva.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Canva;

/// <summary>
/// The folders of the Canva projects in the add window (applications.md, rule 100): the folder asked, or the one the member had open last
/// time, with the way from the top; a folder gone in Canva gives the top. Canva refusing the top means the account cannot read the folders:
/// it is marked to reconnect, and every design is shown as before.
/// </summary>
internal sealed class CanvaFolders(CanvaDbContext db, ICanvaDesignSource source, ISignedInPerson person)
{
    /// <summary>The deepest folder followed from the top.</summary>
    public const int MaxDepth = 10;

    private const string Top = "root";

    public async Task<CanvaDesignList?> OpenAsync(string access, string? path, CancellationToken cancellationToken)
    {
        var ids = (path ?? await RememberedAsync(cancellationToken).ConfigureAwait(false))
            .Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(id => id != Top).Take(MaxDepth).ToList();
        var way = new List<CanvaFolder>();
        foreach (var id in ids)
        {
            if (await source.FolderNameAsync(access, id, cancellationToken).ConfigureAwait(false) is not { } name)
            {
                way.Clear();
                break;
            }

            way.Add(new CanvaFolder(id, name));
        }

        var items = await source.FolderAsync(access, way.Count > 0 ? way[^1].Id : Top, cancellationToken).ConfigureAwait(false);
        if (items is null && way.Count > 0)
        {
            way.Clear();
            items = await source.FolderAsync(access, Top, cancellationToken).ConfigureAwait(false);
        }

        if (items is null)
        {
            await db.Accounts.ExecuteUpdateAsync(a => a.SetProperty(x => x.ReadsFolders, false), cancellationToken).ConfigureAwait(false);
            return null;
        }

        await RememberAsync(string.Join('/', way.Select(f => f.Id)), cancellationToken).ConfigureAwait(false);
        return new CanvaDesignList(CanvaReach.Ready, items.Designs.Take(ICanvaDesigns.MaxDesigns).ToList())
        {
            ByFolder = true,
            Folders = items.Folders,
            Path = way,
        };
    }

    private async Task<string> RememberedAsync(CancellationToken cancellationToken) =>
        await db.FolderPlaces.AsNoTracking().Where(p => p.AccountId == person.Account!.Id).Select(p => p.Path)
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) ?? "";

    /// <summary>Two windows opened at once by the same member: the second one's folder is dropped.</summary>
    private async Task RememberAsync(string path, CancellationToken cancellationToken)
    {
        if (path.Length > CanvaFolderPlace.PathMaxLength)
        {
            return;
        }

        var place = await db.FolderPlaces.SingleOrDefaultAsync(p => p.AccountId == person.Account!.Id, cancellationToken).ConfigureAwait(false);
        if (place?.Path == path)
        {
            return;
        }

        if (place is null)
        {
            place = new CanvaFolderPlace { AccountId = person.Account!.Id };
            db.FolderPlaces.Add(place);
        }

        place.Path = path;
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
        }
    }
}
