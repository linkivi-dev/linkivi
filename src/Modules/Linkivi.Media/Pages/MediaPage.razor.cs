namespace Linkivi.Media.Pages;

/// <summary>The retouch of an image and where the page goes after a post (spec medias.md, rules 13 and 14).</summary>
public sealed partial class MediaPage
{
    private async Task RetouchAsync()
    {
        if (target is null || Edit is null || !Access.CanEdit)
        {
            return;
        }

        var (outcome, id) = Edit.Action switch
        {
            "restore" => await Retoucher.RestoreAsync(target.Id),
            "copy" => await Retoucher.SaveAsync(target.Id, Edit.ToRetouch(), T["CopyName", target.Name]),
            _ => await Retoucher.SaveAsync(target.Id, Edit.ToRetouch()),
        };
        if (outcome == RetouchOutcome.Done && id is { } done)
        {
            await FollowFolderAsync(target.Id, done);
            var what = Edit.Action switch { "restore" => "Restored", "copy" => "Copied", _ => "Retouched" };
            Navigation.NavigateTo(WithDone(Link("open", done), what));
            return;
        }

        error = outcome switch
        {
            RetouchOutcome.Unreadable => T["RetouchUnreadable"].Value,
            RetouchOutcome.NoOriginal => T["NoOriginal"].Value,
            RetouchOutcome.LibraryFull => T["RefusalLibraryFull"].Value,
            RetouchOutcome.MediaLimit => T["RefusalMediaLimit"].Value,
            _ => T["Gone"].Value,
        };
    }

    /// <summary>The address asked by the viewer after a rename, kept only when it is a page of the library.</summary>
    private static string? Next(string? then) =>
        then is { Length: > 0 } && (then == "/media" || then.StartsWith("/media?", StringComparison.Ordinal)) ? then : null;

    private static string WithDone(string address, string done) =>
        address + (address.Contains('?', StringComparison.Ordinal) ? "&" : "?") + "done=" + done;
}
