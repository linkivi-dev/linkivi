namespace Linkivi.Folders.Contracts;

/// <summary>
/// The folder of each item, for the drop-downs and choosers that name lists, scenes, media or compositions (interface.md, rule 28): items in no folder
/// first, then each folder by name with a grey title. One per request: the page calls <see cref="ReadAsync"/> before drawing its choosers.
/// </summary>
public sealed class FolderLabels(IFolders folders)
{
    private readonly Dictionary<FolderKind, FolderShelf> shelves = [];

    public async Task ReadAsync(CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(folders);
        foreach (var kind in Enum.GetValues<FolderKind>())
        {
            shelves[kind] = await folders.ShelfAsync(kind, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>The folders of a page; none before <see cref="ReadAsync"/>.</summary>
    public FolderShelf Shelf(FolderKind kind) => shelves.GetValueOrDefault(kind, FolderShelf.Empty);

    /// <summary>The name of the folder holding <paramref name="item"/>; null in none or before <see cref="ReadAsync"/>.</summary>
    public string? Of(FolderKind kind, Guid item) => shelves.TryGetValue(kind, out var shelf) ? shelf.Of(item)?.Name : null;

    /// <summary>The items in the order of a chooser: in no folder first, then by folder name, each keeping its own order.</summary>
    public IReadOnlyList<T> Order<T>(FolderKind kind, IEnumerable<T> items, Func<T, Guid> id)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(id);
        return [.. items.Select((item, index) => (item, index, folder: Of(kind, id(item))))
            .OrderBy(x => x.folder is not null)
            .ThenBy(x => x.folder, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(x => x.index)
            .Select(x => x.item)];
    }
}
