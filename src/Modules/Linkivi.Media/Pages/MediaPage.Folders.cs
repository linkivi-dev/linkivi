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

    [SupplyParameterFromQuery(Name = "rename")]
    private Guid? RenameFolder { get; set; }

    [SupplyParameterFromQuery(Name = "deletefolder")]
    private bool DeleteFolder { get; set; }

    [SupplyParameterFromQuery(Name = "f")]
    private Guid? DoneFolder { get; set; }

    [SupplyParameterFromQuery(Name = "fn")]
    private int DoneCount { get; set; }

    [SupplyParameterFromQuery(Name = "ferr")]
    private string? FolderError { get; set; }

    [SupplyParameterFromForm(Name = "Drop")]
    private FolderDrop? Drop { get; set; }

    [SupplyParameterFromForm(Name = "Rename", FormName = "folder-rename")]
    private FolderRename? Rename { get; set; }

    [SupplyParameterFromForm(Name = "Undo", FormName = "folder-undo")]
    private FolderUndo? Undo { get; set; }

    [SupplyParameterFromForm(Name = "Remove", FormName = "folder-delete")]
    private FolderUndo? Remove { get; set; }

    private FolderShelf shelf = FolderShelf.Empty;
    private FolderView? folder;
    private IReadOnlyList<MediaFolderCard> folderCards = [];
    private FolderDone? folderDone;

    /// <summary>Outside folders, without search nor filter: the folders come first and their media stay in them.</summary>
    private bool AtRoot => folder is null && query.Search is null && !query.Filtered;

    private IReadOnlyList<FolderChoice> Choices => [.. shelf.Folders.Select(f => new FolderChoice(f.Id, f.Name))];

    private string CountOf(int n) => T[n == 1 ? "CountOne" : "CountMany", n];

    private async Task LoadFoldersAsync()
    {
        shelf = await Folders.ShelfAsync(FolderKind.Media);
        folder = shelf.Find(query.Folder);
        folderDone = FolderDone.Read(Done, DoneFolder, DoneCount);
        if (!AtRoot)
        {
            return;
        }

        var cards = await Media.CardsAsync(shelf.Placed);
        folderCards = [.. shelf.Folders.Select(f =>
        {
            var inside = cards.Where(c => f.Items.Contains(c.Id)).OrderBy(c => f.Items.ToList().IndexOf(c.Id)).ToList();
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

    private async Task NewFolderAsync()
    {
        var made = await Folders.CreateAsync(FolderKind.Media, F["NewFolder"], []);
        Navigation.NavigateTo(Here(null, $"rename={made.Id}"));
    }

    private async Task DropAsync()
    {
        if (Drop is null || !Access.CanEdit)
        {
            return;
        }

        var ids = (await Media.CardsAsync(Drop.ItemIds)).Select(c => c.Id).ToList();
        var step = await Folders.DropAsync(FolderKind.Media, ids, Drop.Target, folder?.Id, F["NewFolder"]);
        Navigate(step, step.Done == "created" ? null : folder?.Id);
    }

    private async Task RenameFolderAsync()
    {
        if (Rename is null)
        {
            return;
        }

        var outcome = await Folders.RenameAsync(FolderKind.Media, Rename.Id, Rename.Name);
        var inFolder = folder?.Id;
        Navigation.NavigateTo(outcome == FolderOutcome.Done
            ? Here(inFolder, new FolderDone(FolderDoneKind.Renamed, Rename.Id, 0).Query)
            : Here(inFolder, $"rename={Rename.Id}&ferr={outcome}"));
    }

    private async Task UndoFolderAsync()
    {
        if (Undo is not null)
        {
            Navigate(await Folders.UndoAsync(FolderKind.Media, Undo.Id, Undo.Action), null);
        }
    }

    private async Task DeleteFolderAsync()
    {
        if (Remove is null || shelf.Find(Remove.Id) is not { } gone)
        {
            Navigation.NavigateTo(Here(null, "ferr=Gone"));
            return;
        }

        var count = (await Media.CardsAsync(gone.Items)).Count;
        await Folders.DeleteAsync(FolderKind.Media, gone.Id);
        Navigation.NavigateTo(Here(null, new FolderDone(FolderDoneKind.Deleted, gone.Id, count).Query));
    }

    /// <summary>A media made from another (retouch, copy) takes its folder.</summary>
    private async Task FollowFolderAsync(Guid from, Guid made)
    {
        if (from != made && shelf.Of(from) is { } kept)
        {
            await Folders.MoveAsync(FolderKind.Media, [made], kept.Id);
        }
    }

    private void Navigate(FolderStep step, Guid? inFolder)
    {
        if (step.Done.Length == 0)
        {
            Navigation.NavigateTo(Here(inFolder, step.Outcome == FolderOutcome.Done ? null : $"ferr={step.Outcome}"));
            return;
        }

        var kind = Enum.Parse<FolderDoneKind>(step.Done, ignoreCase: true);
        var more = new FolderDone(kind, step.Folder, step.Count).Query + (step.Rename is { } r ? $"&rename={r}" : "");
        Navigation.NavigateTo(Here(inFolder, more));
    }
}
