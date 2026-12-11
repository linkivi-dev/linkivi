using Linkivi.Folders.Contracts;
using Linkivi.Playlists.Compositions;
using Linkivi.Ui;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;

namespace Linkivi.Playlists.Pages;

/// <summary>A folder of Compositions drawn as a card: how many it holds and the first four (interface.md, rule 17).</summary>
internal sealed record CompositionFolderCard(Guid Id, string Name, int Count, IReadOnlyList<CompositionCard> Inside);

/// <summary>The folders of the Compositions page (interface.md, rules 17 to 30).</summary>
public partial class CompositionsPage
{
    [Inject]
    private IFolders Folders { get; set; } = null!;

    [Inject]
    private IStringLocalizer<FolderText> F { get; set; } = null!;

    private FolderDesk desk = null!;
    private IReadOnlyList<CompositionFolderCard> folderCards = [];
    private FolderDone? folderDone;

    private FolderShelf shelf => desk.Shelf;

    private FolderView? folder => desk.Folder;

    /// <summary>Outside folders, without search nor filter: the folders come first and their compositions stay in them.</summary>
    private bool AtRoot => folder is null && query.Search is null && !query.Filtered;

    private IReadOnlyList<FolderChoice> Choices => [.. shelf.Folders.Select(f => new FolderChoice(f.Id, f.Name))];

    /// <summary>« Nouvelle composition » inside a folder: the composition goes in it.</summary>
    private string NewHref => folder is null ? "/compositions/new" : $"/compositions/new?folder={folder.Id}";

    private string CountOf(int n) => T[n == 1 ? "CountOne" : "CountMany", n];

    /// <summary>Made before the page's first wait: the page can be drawn while it reads.</summary>
    private void MakeDesk() =>
        desk = new FolderDesk(Folders, FolderKind.Composition, F["NewFolder"], Here, address => Navigation.NavigateTo(address));

    private async Task LoadFoldersAsync()
    {
        await desk.LoadAsync(query.Folder);
        folderDone = FolderDoneShown;
        if (AtRoot)
        {
            folderCards = [.. shelf.Folders.Select(f =>
            {
                var inside = cards.Where(c => f.Items.Contains(c.Id)).ToList();
                return new CompositionFolderCard(f.Id, f.Name, inside.Count, [.. inside.Take(4)]);
            })];
        }
    }

    /// <summary>The page in <paramref name="inFolder"/>, with its search and filters, and <paramref name="more"/> added.</summary>
    private string Here(Guid? inFolder, string? more = null)
    {
        var address = query.With(FilterQuery.FolderKey, inFolder?.ToString());
        return more is null ? address : address + (address.Contains('?', StringComparison.Ordinal) ? "&" : "?") + more;
    }

    private string FolderMessage(FolderDone done) =>
        FolderWords.Message(F, done, shelf.Find(done.Folder)?.Name, CountOf(done.Count), T["Title"]);

    private Task NewFolderAsync() => desk.NewAsync();

    private Task DropAsync() => Drop is null || !Access.CanEdit
        ? Task.CompletedTask
        : desk.DropAsync([.. Drop.ItemIds.Where(id => cards.Any(c => c.Id == id))], Drop.Target);

    private Task RenameFolderAsync() => Rename is null ? Task.CompletedTask : desk.RenameAsync(Rename.Id, Rename.Name);

    private Task UndoFolderAsync() => Undo is null ? Task.CompletedTask : desk.UndoAsync(Undo.Id, Undo.Action);

    private Task DeleteFolderAsync() => Remove is null
        ? Task.CompletedTask
        : desk.DeleteAsync(Remove.Id, ids => Task.FromResult(cards.Count(c => ids.Contains(c.Id))));
}
