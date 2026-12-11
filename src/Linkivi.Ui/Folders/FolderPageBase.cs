using Microsoft.AspNetCore.Components;

namespace Linkivi.Ui;

/// <summary>
/// What every page with folders reads from its address and its forms (interface.md, rules 17 to 30): the folder to name or delete, the message
/// after an action, and the forms of the folders' components (FolderCard, FolderTitle, NewSplit, FolderDropForm, FolderToast, FolderDeleteDialog).
/// </summary>
public abstract class FolderPageBase : ComponentBase
{
    /// <summary>The folder whose name is a field.</summary>
    [SupplyParameterFromQuery(Name = "rename")]
    protected Guid? RenameFolder { get; set; }

    [SupplyParameterFromQuery(Name = "deletefolder")]
    protected bool DeleteFolder { get; set; }

    [SupplyParameterFromQuery(Name = "done")]
    protected string? DoneQuery { get; set; }

    [SupplyParameterFromQuery(Name = "f")]
    protected Guid? DoneFolder { get; set; }

    [SupplyParameterFromQuery(Name = "fn")]
    protected int DoneCount { get; set; }

    [SupplyParameterFromQuery(Name = "ferr")]
    protected string? FolderError { get; set; }

    [SupplyParameterFromForm(Name = "Drop")]
    protected FolderDrop? Drop { get; set; }

    [SupplyParameterFromForm(Name = "Rename", FormName = "folder-rename")]
    protected FolderRename? Rename { get; set; }

    [SupplyParameterFromForm(Name = "Undo", FormName = "folder-undo")]
    protected FolderUndo? Undo { get; set; }

    [SupplyParameterFromForm(Name = "Remove", FormName = "folder-delete")]
    protected FolderUndo? Remove { get; set; }

    /// <summary>The message after a folder action, if the address asks for one.</summary>
    protected FolderDone? FolderDoneShown => FolderDone.Read(DoneQuery, DoneFolder, DoneCount);
}
