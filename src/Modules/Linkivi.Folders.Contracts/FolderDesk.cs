namespace Linkivi.Folders.Contracts;

/// <summary>
/// The folders of one page while it is shown (interface.md, rules 17 to 30): the folder opened, and each action followed by the page's address
/// with its message. <paramref name="here"/> builds the page's address in a folder (null: outside folders) with more parameters;
/// <paramref name="go"/> navigates there.
/// </summary>
public sealed class FolderDesk(IFolders folders, FolderKind kind, string newName, Func<Guid?, string?, string> here, Action<string> go)
{
    public FolderShelf Shelf { get; private set; } = FolderShelf.Empty;

    /// <summary>The folder the page shows, if any.</summary>
    public FolderView? Folder { get; private set; }

    public async Task LoadAsync(Guid? asked, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(folders);
        Shelf = await folders.ShelfAsync(kind, cancellationToken).ConfigureAwait(false);
        Folder = Shelf.Find(asked);
    }

    /// <summary>The items of the page to show: those of the folder opened; outside folders, those in none, unless <paramref name="everywhere"/> (a search or a filter).</summary>
    public IReadOnlyList<T> Scope<T>(IReadOnlyList<T> items, Func<T, Guid> id, bool everywhere)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(id);
        if (Folder is { } folder)
        {
            return [.. items.Where(i => folder.Items.Contains(id(i)))];
        }

        if (everywhere)
        {
            return items;
        }

        var placed = Shelf.Placed;
        return [.. items.Where(i => !placed.Contains(id(i)))];
    }

    public async Task NewAsync()
    {
        var made = await folders.CreateAsync(kind, newName, []).ConfigureAwait(false);
        go(here(null, $"rename={made.Id}"));
    }

    /// <param name="items">The items dropped, already checked to be the page's own.</param>
    /// <param name="target">A folder or item id, « out » or « new ».</param>
    public async Task DropAsync(IReadOnlyCollection<Guid> items, string? target)
    {
        var step = await folders.DropAsync(kind, items, target, Folder?.Id, newName).ConfigureAwait(false);
        Go(step.Done == "created" ? null : Folder?.Id, step.Query);
    }

    public async Task RenameAsync(Guid id, string? name)
    {
        var outcome = await folders.RenameAsync(kind, id, name).ConfigureAwait(false);
        Go(Folder?.Id, outcome == FolderOutcome.Done ? new FolderStep("renamed", id).Query : $"rename={id}&ferr={outcome}");
    }

    public async Task UndoAsync(Guid id, string? action) => Go(null, (await folders.UndoAsync(kind, id, action).ConfigureAwait(false)).Query);

    /// <param name="id">The folder.</param>
    /// <param name="count">How many of its items the page still has.</param>
    public async Task DeleteAsync(Guid id, Func<IReadOnlyList<Guid>, Task<int>> count)
    {
        ArgumentNullException.ThrowIfNull(count);
        if (Shelf.Find(id) is not { } gone)
        {
            Go(null, "ferr=Gone");
            return;
        }

        var held = await count(gone.Items).ConfigureAwait(false);
        await folders.DeleteAsync(kind, id).ConfigureAwait(false);
        Go(null, new FolderStep("deleted", id, held).Query);
    }

    /// <summary>An item made from another (a retouch, a copy) takes its folder.</summary>
    public async Task FollowAsync(Guid from, Guid made)
    {
        if (from != made && Shelf.Of(from) is { } kept)
        {
            await folders.MoveAsync(kind, [made], kept.Id).ConfigureAwait(false);
        }
    }

    /// <summary>New items made inside the folder shown go in it.</summary>
    public async Task KeepAsync(IReadOnlyCollection<Guid> made)
    {
        if (Folder is { } folder && made.Count > 0)
        {
            await folders.MoveAsync(kind, made, folder.Id).ConfigureAwait(false);
        }
    }

    private void Go(Guid? inFolder, string query) => go(here(inFolder, query.Length == 0 ? null : query));
}
