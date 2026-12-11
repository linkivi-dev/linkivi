using Linkivi.Folders.Contracts;
using Linkivi.Screens.Scenes;
using Linkivi.Ui;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;

namespace Linkivi.Screens.Pages.Scenes;

/// <summary>A folder of Scènes drawn as a card: how many scenes it holds and the layout of the first four (interface.md, rule 17).</summary>
internal sealed record SceneFolderCard(Guid Id, string Name, int Count, IReadOnlyList<SceneRow> Inside);

/// <summary>The folders of the Scènes page (interface.md, rules 17 to 30).</summary>
public sealed partial class ScenesPage
{
    [Inject]
    private IFolders Folders { get; set; } = null!;

    [Inject]
    private IStringLocalizer<FolderText> F { get; set; } = null!;

    private FolderDesk desk = null!;
    private IReadOnlyList<SceneFolderCard> folderCards = [];
    private FolderDone? folderDone;

    private FolderShelf shelf => desk.Shelf;

    private FolderView? folder => desk.Folder;

    /// <summary>Outside folders, without search nor filter: the folders come first and their scenes stay in them.</summary>
    private bool AtRoot => folder is null && query.Search is null && !query.Filtered;

    private IReadOnlyList<FolderChoice> Choices => [.. shelf.Folders.Select(f => new FolderChoice(f.Id, f.Name))];

    private string CountOf(int n) => T[n == 1 ? "CountOne" : "CountMany", n];

    private void MakeDesk() =>
        desk = new FolderDesk(Folders, FolderKind.Scene, F["NewFolder"], Here, address => Navigation.NavigateTo(address));

    private async Task LoadFoldersAsync()
    {
        await desk.LoadAsync(query.Folder);
        folderDone = FolderDoneShown;
        if (AtRoot)
        {
            folderCards = [.. shelf.Folders.Select(f =>
            {
                var inside = scenes.Where(s => f.Items.Contains(s.Id)).ToList();
                return new SceneFolderCard(f.Id, f.Name, inside.Count, [.. inside.Take(4)]);
            })];
        }
    }

    /// <summary>The page with one more parameter, its search, filters and folder kept.</summary>
    private string Link(string parameter) => $"/scenes?{parameter}{query.Query}";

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
        : desk.DropAsync([.. Drop.ItemIds.Where(id => scenes.Any(s => s.Id == id))], Drop.Target);

    private Task RenameFolderAsync() => Rename is null ? Task.CompletedTask : desk.RenameAsync(Rename.Id, Rename.Name);

    private Task UndoFolderAsync() => Undo is null ? Task.CompletedTask : desk.UndoAsync(Undo.Id, Undo.Action);

    private Task DeleteFolderAsync() => Remove is null
        ? Task.CompletedTask
        : desk.DeleteAsync(Remove.Id, ids => Task.FromResult(scenes.Count(s => ids.Contains(s.Id))));
}
