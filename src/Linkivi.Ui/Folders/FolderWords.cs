using Microsoft.Extensions.Localization;

namespace Linkivi.Ui;

/// <summary>The message after a folder action (interface.md, rule 30), in the page's words.</summary>
public static class FolderWords
{
    /// <param name="t">The words of the folders.</param>
    /// <param name="done">What was done.</param>
    /// <param name="folder">The folder's name, when it still exists.</param>
    /// <param name="items">« 2 médias », for the count of the message.</param>
    /// <param name="page">« Médias ».</param>
    public static string Message(IStringLocalizer<FolderText> t, FolderDone done, string? folder, string items, string page)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(done);
        return done.Kind switch
        {
            FolderDoneKind.Created => done.Count > 0 ? t["Created", folder ?? "", items] : t["CreatedEmpty", folder ?? ""],
            FolderDoneKind.Moved => t["Moved", folder ?? "", items],
            FolderDoneKind.Out => t["Out", items],
            FolderDoneKind.Deleted => done.Count > 0 ? t["Deleted", items, page] : t["DeletedEmpty"],
            FolderDoneKind.Restored => t["Restored"],
            FolderDoneKind.Renamed => t["Renamed"],
            _ => t["Undone"],
        };
    }

    /// <summary>« Annuler » of the message: after a new folder, remove it; after a delete, bring it back.</summary>
    public static string? UndoAction(FolderDone done) => done?.Kind switch
    {
        FolderDoneKind.Created => "undo",
        FolderDoneKind.Deleted => "restore",
        _ => null,
    };

    public static string Error(IStringLocalizer<FolderText> t, string outcome)
    {
        ArgumentNullException.ThrowIfNull(t);
        return t[outcome switch { "NameMissing" or "NameTooLong" or "NameTaken" => outcome, _ => "Gone" }];
    }
}
