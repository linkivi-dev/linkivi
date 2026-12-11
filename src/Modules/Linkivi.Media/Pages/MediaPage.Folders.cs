using Linkivi.Folders.Contracts;
using Linkivi.Ui;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;

namespace Linkivi.Media.Pages;

/// <summary>A folder of Médias drawn as a card: how many media it holds and up to four of them (interface.md, rule 17).</summary>
internal sealed record MediaFolderCard(Guid Id, string Name, int Count, IReadOnlyList<Guid> Thumbs);

/// <summary>The folders of Médias (interface.md, rules 17 to 30): the folder shown, its cards, and the forms that change them.</summary>
public sealed partial class MediaPage
{
    [Inject]
    private IFolders Folders { get; set; } = null!;

    [Inject]
    private IStringLocalizer<FolderText> F { get; set; } = null!;

    private FolderDesk desk = null!;
    private IReadOnlyList<MediaFolderCard> folderCards = [];
    private FolderDone? folderDone;

    private FolderShelf shelf => desk.Shelf;

    private FolderView? folder => desk.Folder;

    /// <summary>Outside folders, without search nor filter: the folders come first and their media stay in them.</summary>
    private bool AtRoot => folder is null && query.Search is null && !query.Filtered;

    private IReadOnlyList<FolderChoice> Choices => [.. shelf.Folders.Select(f => new FolderChoice(f.Id, f.Name))];

    private string CountOf(int n) => T[n == 1 ? "CountOne" : "CountMany", n];

    private async Task LoadFoldersAsync()
    {
        desk = new FolderDesk(Folders, FolderKind.Media, F["NewFolder"], Here, address => Navigation.NavigateTo(address));
        await desk.LoadAsync(query.Folder);
        folderDone = FolderDoneShown;
        if (!AtRoot)
        {
            return;
        }

        var cards = await Media.CardsAsync(shelf.Placed);
        folderCards = [.. shelf.Folders.Select(f =>
        {
            var inside = f.Items.Select(id => cards.FirstOrDefault(c => c.Id == id)).OfType<MediaCard>().ToList();
            return new MediaFolderCard(f.Id, f.Name, inside.Count, [.. inside.Where(c => c.State == MediaState.Ready).Take(4).Select(c => c.Id)]);
        })];
    }

    /// <summary>The filter of the page within its place: the folder shown, or outside folders the media of none, unless a search or a filter looks everywhere.</summary>
    private MediaFilter Scoped(MediaFilter filter) =>
        folder is not null ? filter with { Only = folder.Items } : AtRoot ? filter with { Except = shelf.Placed } : filter;

    /// <summary>The page in <paramref name="inFolder"/>, with its search and filters, and <paramref name="more"/> added.</summary>
    private string Here(Guid? inFolder, string? more = null)
    {
        var address = query.With(FilterQuery.FolderKey, inFolder?.ToString());
        return more is null ? address : address + (address.Contains('?', StringComparison.Ordinal) ? "&" : "?") + more;
    }

    private string FolderMessage(FolderDone done) =>
        FolderWords.Message(F, done, shelf.Find(done.Folder)?.Name, CountOf(done.Count), T["Title"]);

    private Task NewFolderAsync() => desk.NewAsync();

    private async Task DropAsync()
    {
        if (Drop is not null && Access.CanEdit)
        {
            await desk.DropAsync([.. (await Media.CardsAsync(Drop.ItemIds)).Select(c => c.Id)], Drop.Target);
        }
    }

    private Task RenameFolderAsync() => Rename is null ? Task.CompletedTask : desk.RenameAsync(Rename.Id, Rename.Name);

    private Task UndoFolderAsync() => Undo is null ? Task.CompletedTask : desk.UndoAsync(Undo.Id, Undo.Action);

    private Task DeleteFolderAsync() => Remove is null ? Task.CompletedTask : desk.DeleteAsync(Remove.Id, async ids => (await Media.CardsAsync(ids)).Count);
}
