using Linkivi.Google.Contracts;
using Microsoft.AspNetCore.Components;

namespace Linkivi.Playlists.Pages;

/// <summary>The files chosen in the add window of Google Drive, and the Google Drive contents of the list (applications.md, rules 130 to 130 quater).</summary>
public partial class PlaylistPage
{
    /// <summary>The settings posted in the window of a Google Drive content, when one was refused.</summary>
    private GoogleDriveSettings? postedDrive;

    [Inject]
    private GoogleDriveEditor DriveContents { get; set; } = null!;

    /// <summary>The files ticked make a new content, or go after those of the content open.</summary>
    private async Task PickDriveAsync()
    {
        var chosen = Many("FileId");
        if (chosen.Count == 0)
        {
            dialogError = GoogleText["DriveNothingChosen"].Value;
            return;
        }

        var adding = Opened is { IsGoogleDrive: true } open ? open.Id : (Guid?)null;
        await AfterGoogleAsync(await DriveContents.AddAsync(Id, PostedVersion, chosen, Position - 1, adding),
            adding is null ? "?done=Added" : $"?content={adding}", "", GoogleFileKind.Drive);
    }

    /// <summary>
    /// The window of a Google Drive content: « Retirer de la liste », « Enregistrer », « Ajouter depuis Google Drive… » or « Mettre à jour depuis
    /// Google », which keep the settings first. A refused setting is told under its field and nothing is saved.
    /// </summary>
    private async Task SaveDriveAsync(ContentView content)
    {
        var act = Form("act");
        if (act == "remove")
        {
            var removed = await Editor.RemoveAsync(Id, content.Id, PostedVersion);
            if (removed == PlaylistOutcome.Done)
            {
                await DriveContents.TidyAsync();
            }

            await AfterAsync(removed, "?done=Removed");
            return;
        }

        var saved = content.GoogleDrive!;
        (var settings, contentErrors) = GoogleDriveForm.Read(Form, Many, saved);
        postedDrive = settings;
        if (contentErrors.Count > 0)
        {
            return;
        }

        if (act == "update")
        {
            var updated = await DriveContents.UpdateAsync(Id, content.Id, PostedVersion, settings);
            await AfterGoogleAsync(updated == GoogleAddOutcome.UpToDate ? GoogleAddOutcome.Done : updated,
                $"?content={content.Id}" + (updated == GoogleAddOutcome.UpToDate ? "&done=UpToDate" : ""), "Update", GoogleFileKind.Drive);
            return;
        }

        var adding = act == "addmore";
        var outcome = adding && Applications.Write(settings) == Applications.Write(saved)
            ? PlaylistOutcome.Done : await DriveContents.SaveAsync(Id, content.Id, PostedVersion, settings);
        if (outcome == PlaylistOutcome.Done && settings.Files.Count < saved.Files.Count)
        {
            await DriveContents.TidyAsync();
        }

        await AfterAsync(outcome, adding ? $"?add={Applications.GoogleDrive}&content={content.Id}" : "?done=Saved");
    }
}
