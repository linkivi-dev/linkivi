namespace Linkivi.Folders.Contracts;

/// <summary>Where a page goes after a folder action: the message (« created », « moved »…), the folder it names, how many items, the folder to name.</summary>
public sealed record FolderStep(string Done, Guid? Folder = null, int Count = 0, Guid? Rename = null, FolderOutcome Outcome = FolderOutcome.Done)
{
    /// <summary>
    /// What the page adds to its address: « done=folder-created&amp;f=…&amp;fn=2&amp;rename=… », read back by the page's message (Linkivi.Ui.FolderDone),
    /// or « ferr=NameTaken » when it failed. Empty when nothing happened.
    /// </summary>
    public string Query
    {
        get
        {
            if (Done.Length == 0)
            {
                return Outcome == FolderOutcome.Done ? "" : $"ferr={Outcome}";
            }

            var query = "done=folder-" + Done + (Folder is { } f ? $"&f={f}" : "") + (Count > 0 ? $"&fn={Count.ToString(System.Globalization.CultureInfo.InvariantCulture)}" : "");
            return Rename is { } r ? query + $"&rename={r}" : query;
        }
    }
}

/// <summary>The folder actions every page runs the same way (interface.md, rules 19 to 25).</summary>
public static class FolderActions
{
    /// <summary>
    /// <paramref name="target"/> is a folder or item id, « out » or « new ». <paramref name="inside"/> is the folder the page shows: there, items
    /// dropped on another item stay where they are (one level only).
    /// </summary>
    public static async Task<FolderStep> DropAsync(
        this IFolders folders, FolderKind kind, IReadOnlyCollection<Guid> items, string? target, Guid? inside, string newName, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(folders);
        ArgumentNullException.ThrowIfNull(items);
        if (items.Count == 0)
        {
            return new FolderStep("");
        }

        switch (target)
        {
            case "new":
                var made = await folders.CreateAsync(kind, newName, items, cancellationToken).ConfigureAwait(false);
                return new FolderStep("created", made.Id, made.Items.Count, made.Id);
            case "out" or null or "":
                await folders.MoveAsync(kind, items, null, cancellationToken).ConfigureAwait(false);
                return new FolderStep("out", null, items.Count);
        }

        if (!Guid.TryParse(target, out var on))
        {
            return new FolderStep("");
        }

        var shelf = await folders.ShelfAsync(kind, cancellationToken).ConfigureAwait(false);
        if (inside is not null && shelf.Find(on) is null)
        {
            return new FolderStep("");
        }

        var result = await folders.DropAsync(kind, items, on, newName, cancellationToken).ConfigureAwait(false);
        return result.Effect switch
        {
            DropEffect.Created => new FolderStep("created", result.FolderId, result.Count, result.FolderId),
            DropEffect.Moved => new FolderStep("moved", result.FolderId, result.Count),
            DropEffect.Out => new FolderStep("out", null, result.Count),
            _ => new FolderStep(""),
        };
    }

    /// <summary>« Annuler »: « undo » removes the folder just made (its items go back), « restore » brings back a deleted one.</summary>
    public static async Task<FolderStep> UndoAsync(this IFolders folders, FolderKind kind, Guid id, string? action, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(folders);
        if (action == "restore")
        {
            var outcome = await folders.RestoreAsync(kind, id, cancellationToken).ConfigureAwait(false);
            return outcome == FolderOutcome.Done ? new FolderStep("restored", id) : new FolderStep("", Outcome: outcome);
        }

        var removed = await folders.DeleteAsync(kind, id, cancellationToken).ConfigureAwait(false);
        return removed is null ? new FolderStep("", Outcome: FolderOutcome.Gone) : new FolderStep("undone");
    }
}
