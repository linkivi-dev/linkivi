namespace Linkivi.Folders.Contracts;

/// <summary>The pages whose items can be put in folders (interface.md, rules 17 to 30). Each page has its own folders.</summary>
public enum FolderKind
{
    Media,
    Composition,
    Playlist,
    Scene,
}

/// <summary>A folder of a page and the items put in it, oldest first. Ids may name items deleted since: the page keeps its own.</summary>
public sealed record FolderView(Guid Id, string Name, IReadOnlyList<Guid> Items);

/// <summary>The folders of a page, by name.</summary>
public sealed record FolderShelf(IReadOnlyList<FolderView> Folders)
{
    private Dictionary<Guid, FolderView>? byItem;

    public static FolderShelf Empty { get; } = new([]);

    public FolderView? Find(Guid? id) => id is { } folder ? Folders.FirstOrDefault(f => f.Id == folder) : null;

    /// <summary>The folder an item is in, if any.</summary>
    public FolderView? Of(Guid item)
    {
        byItem ??= Folders.SelectMany(f => f.Items.Select(i => (i, f))).ToDictionary(p => p.i, p => p.f);
        return byItem.GetValueOrDefault(item);
    }

    /// <summary>Every item put in a folder.</summary>
    public IReadOnlyCollection<Guid> Placed => Folders.SelectMany(f => f.Items).ToHashSet();
}

public enum FolderOutcome
{
    Done,
    NameMissing,
    NameTooLong,
    NameTaken,
    Gone,
}

/// <summary>What a drop did: a folder made with both items, items put in a folder, taken out of one, or nothing.</summary>
public enum DropEffect
{
    None,
    Created,
    Moved,
    Out,
}

public sealed record DropResult(DropEffect Effect, Guid? FolderId = null, string? FolderName = null, int Count = 0);

/// <summary>
/// Folders of Médias, Compositions, Listes and Scènes: one level, one set per page, shared by the whole company. Reading needs a member;
/// changing needs the right to change these pages (owner, administrators, editors). Deleting a folder never deletes its items.
/// </summary>
public interface IFolders
{
    public const int NameMaxLength = 60;

    Task<FolderShelf> ShelfAsync(FolderKind kind, CancellationToken cancellationToken = default);

    /// <summary>A new folder, named <paramref name="name"/> or « name 2 », « name 3 »… when taken, holding <paramref name="items"/>.</summary>
    Task<FolderView> CreateAsync(FolderKind kind, string name, IReadOnlyCollection<Guid> items, CancellationToken cancellationToken = default);

    Task<FolderOutcome> RenameAsync(FolderKind kind, Guid id, string? name, CancellationToken cancellationToken = default);

    /// <summary>Puts <paramref name="items"/> in the folder, or takes them out of theirs when <paramref name="folder"/> is null.</summary>
    Task<FolderOutcome> MoveAsync(FolderKind kind, IReadOnlyCollection<Guid> items, Guid? folder, CancellationToken cancellationToken = default);

    /// <summary>
    /// Drops <paramref name="items"/> on <paramref name="target"/>: a folder takes them in; an item outside any folder makes a new folder
    /// <paramref name="newName"/> with them; an item in a folder brings them into its folder. A null target takes them out of their folder.
    /// </summary>
    Task<DropResult> DropAsync(FolderKind kind, IReadOnlyCollection<Guid> items, Guid? target, string newName, CancellationToken cancellationToken = default);

    /// <summary>Deletes the folder, its items back on the page; kept a day for <see cref="RestoreAsync"/>. Null when it does not exist.</summary>
    Task<FolderView?> DeleteAsync(FolderKind kind, Guid id, CancellationToken cancellationToken = default);

    /// <summary>« Annuler » after a delete: the folder again, with its items that were not put elsewhere since.</summary>
    Task<FolderOutcome> RestoreAsync(FolderKind kind, Guid id, CancellationToken cancellationToken = default);
}
