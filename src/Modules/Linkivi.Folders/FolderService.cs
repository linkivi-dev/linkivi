using Linkivi.Accounts.Contracts;
using Linkivi.Folders.Contracts;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Folders;

/// <summary>The folders of the four pages (interface.md, rules 17 to 30).</summary>
internal sealed class FolderService(FoldersDbContext db, ISignedInPerson person, TimeProvider clock) : IFolders
{
    private static readonly TimeSpan KeptAfterDelete = TimeSpan.FromDays(1);

    public async Task<FolderShelf> ShelfAsync(FolderKind kind, CancellationToken cancellationToken = default)
    {
        if (person.Organization is null)
        {
            return FolderShelf.Empty;
        }

        var folders = await db.Folders.AsNoTracking().Where(f => f.Kind == kind && f.DeletedAt == null)
            .Select(f => new { f.Id, f.Name }).ToListAsync(cancellationToken).ConfigureAwait(false);
        var items = await db.Items.AsNoTracking().Where(i => i.Kind == kind)
            .OrderBy(i => i.PlacedAt).ThenBy(i => i.ItemId).Select(i => new { i.FolderId, i.ItemId }).ToListAsync(cancellationToken).ConfigureAwait(false);
        return new FolderShelf([.. folders
            .OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(f => new FolderView(f.Id, f.Name, [.. items.Where(i => i.FolderId == f.Id).Select(i => i.ItemId)]))]);
    }

    public async Task<FolderView> CreateAsync(FolderKind kind, string name, IReadOnlyCollection<Guid> items, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        DemandEdit();
        var folder = new Folder { Id = Guid.CreateVersion7(), Kind = kind, Name = await FreeNameAsync(kind, Trimmed(name), null, cancellationToken).ConfigureAwait(false), CreatedAt = clock.GetUtcNow() };
        db.Folders.Add(folder);
        await PlaceAsync(kind, items, folder.Id, cancellationToken).ConfigureAwait(false);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new FolderView(folder.Id, folder.Name, [.. items.Distinct()]);
    }

    public async Task<FolderOutcome> RenameAsync(FolderKind kind, Guid id, string? name, CancellationToken cancellationToken = default)
    {
        DemandEdit();
        var trimmed = name?.Trim() ?? "";
        if (trimmed.Length == 0)
        {
            return FolderOutcome.NameMissing;
        }

        if (trimmed.Length > IFolders.NameMaxLength)
        {
            return FolderOutcome.NameTooLong;
        }

        var folder = await LiveAsync(kind, id, cancellationToken).ConfigureAwait(false);
        if (folder is null)
        {
            return FolderOutcome.Gone;
        }

        if (await TakenAsync(kind, trimmed, id, cancellationToken).ConfigureAwait(false))
        {
            return FolderOutcome.NameTaken;
        }

        folder.Name = trimmed;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return FolderOutcome.Done;
    }

    public async Task<FolderOutcome> MoveAsync(FolderKind kind, IReadOnlyCollection<Guid> items, Guid? folder, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        DemandEdit();
        if (folder is { } id && await LiveAsync(kind, id, cancellationToken).ConfigureAwait(false) is null)
        {
            return FolderOutcome.Gone;
        }

        await PlaceAsync(kind, items, folder, cancellationToken).ConfigureAwait(false);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return FolderOutcome.Done;
    }

    public async Task<DropResult> DropAsync(FolderKind kind, IReadOnlyCollection<Guid> items, Guid? target, string newName, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        DemandEdit();
        var moved = items.Where(i => i != target).Distinct().ToList();
        if (moved.Count == 0)
        {
            return new DropResult(DropEffect.None);
        }

        if (target is not { } on)
        {
            await PlaceAsync(kind, moved, null, cancellationToken).ConfigureAwait(false);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return new DropResult(DropEffect.Out, Count: moved.Count);
        }

        var folder = await LiveAsync(kind, on, cancellationToken).ConfigureAwait(false);
        if (folder is null)
        {
            var place = await db.Items.AsNoTracking().FirstOrDefaultAsync(i => i.Kind == kind && i.ItemId == on, cancellationToken).ConfigureAwait(false);
            folder = place is null ? null : await LiveAsync(kind, place.FolderId, cancellationToken).ConfigureAwait(false);
            if (folder is null)
            {
                var created = await CreateAsync(kind, newName, [on, .. moved], cancellationToken).ConfigureAwait(false);
                return new DropResult(DropEffect.Created, created.Id, created.Name, created.Items.Count);
            }
        }

        await PlaceAsync(kind, moved, folder.Id, cancellationToken).ConfigureAwait(false);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new DropResult(DropEffect.Moved, folder.Id, folder.Name, moved.Count);
    }

    public async Task<FolderView?> DeleteAsync(FolderKind kind, Guid id, CancellationToken cancellationToken = default)
    {
        DemandEdit();
        var now = clock.GetUtcNow();
        var old = await db.Folders.Where(f => f.DeletedAt != null && f.DeletedAt < now - KeptAfterDelete).ToListAsync(cancellationToken).ConfigureAwait(false);
        db.Folders.RemoveRange(old);
        var folder = await LiveAsync(kind, id, cancellationToken).ConfigureAwait(false);
        if (folder is null)
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }

        var places = await db.Items.Where(i => i.Kind == kind && i.FolderId == id).OrderBy(i => i.PlacedAt).ToListAsync(cancellationToken).ConfigureAwait(false);
        folder.Returned = [.. places.Select(p => p.ItemId)];
        folder.DeletedAt = now;
        db.Items.RemoveRange(places);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new FolderView(folder.Id, folder.Name, folder.Returned);
    }

    public async Task<FolderOutcome> RestoreAsync(FolderKind kind, Guid id, CancellationToken cancellationToken = default)
    {
        DemandEdit();
        var folder = await db.Folders.FirstOrDefaultAsync(f => f.Id == id && f.Kind == kind && f.DeletedAt != null, cancellationToken).ConfigureAwait(false);
        if (folder is null)
        {
            return FolderOutcome.Gone;
        }

        folder.Name = await FreeNameAsync(kind, folder.Name, id, cancellationToken).ConfigureAwait(false);
        folder.DeletedAt = null;
        var placed = await db.Items.Where(i => i.Kind == kind && folder.Returned.Contains(i.ItemId)).Select(i => i.ItemId).ToListAsync(cancellationToken).ConfigureAwait(false);
        var now = clock.GetUtcNow();
        foreach (var item in folder.Returned.Except(placed))
        {
            db.Items.Add(new FolderItem { Kind = kind, ItemId = item, FolderId = id, PlacedAt = now });
        }

        folder.Returned = [];
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return FolderOutcome.Done;
    }

    private async Task PlaceAsync(FolderKind kind, IReadOnlyCollection<Guid> items, Guid? folder, CancellationToken cancellationToken)
    {
        var ids = items.Distinct().ToList();
        var existing = await db.Items.Where(i => i.Kind == kind && ids.Contains(i.ItemId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        var now = clock.GetUtcNow();
        if (folder is not { } id)
        {
            db.Items.RemoveRange(existing);
            return;
        }

        foreach (var item in ids)
        {
            if (existing.FirstOrDefault(e => e.ItemId == item) is { } place)
            {
                if (place.FolderId != id)
                {
                    place.FolderId = id;
                    place.PlacedAt = now;
                }
            }
            else
            {
                db.Items.Add(new FolderItem { Kind = kind, ItemId = item, FolderId = id, PlacedAt = now });
            }

            now = now.AddTicks(1);
        }
    }

    private Task<Folder?> LiveAsync(FolderKind kind, Guid id, CancellationToken cancellationToken) =>
        db.Folders.FirstOrDefaultAsync(f => f.Id == id && f.Kind == kind && f.DeletedAt == null, cancellationToken);

    private async Task<bool> TakenAsync(FolderKind kind, string name, Guid? but, CancellationToken cancellationToken)
    {
        var names = await db.Folders.Where(f => f.Kind == kind && f.DeletedAt == null && f.Id != but).Select(f => f.Name)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return names.Any(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<string> FreeNameAsync(FolderKind kind, string name, Guid? but, CancellationToken cancellationToken)
    {
        var candidate = name;
        for (var n = 2; await TakenAsync(kind, candidate, but, cancellationToken).ConfigureAwait(false); n++)
        {
            var suffix = " " + n;
            candidate = name[..Math.Min(name.Length, IFolders.NameMaxLength - suffix.Length)] + suffix;
        }

        return candidate;
    }

    private static string Trimmed(string name)
    {
        var trimmed = name.Trim();
        return trimmed.Length == 0 ? "?" : trimmed[..Math.Min(trimmed.Length, IFolders.NameMaxLength)];
    }

    private void DemandEdit()
    {
        if (person.Organization?.Role is not (MemberRole.Owner or MemberRole.Admin or MemberRole.Editor))
        {
            throw new UnauthorizedAccessException("Only those who change the pages put items in folders.");
        }
    }
}
