using Linkivi.Google.Contracts;
using Microsoft.AspNetCore.Components;

namespace Linkivi.Playlists.Pages;

/// <summary>The add window of Google Slides and the Google Slides contents of the list (applications.md, rules 122 to 127; ADR 0043).</summary>
public partial class PlaylistPage
{
    private GoogleFileList googleFiles = new(GoogleReach.Ready, []);

    private IReadOnlyDictionary<string, int> googleUses = new Dictionary<string, int>();

    /// <summary>The copies of the Google Slides contents of the list, for their progress and their problems.</summary>
    private IReadOnlyDictionary<Guid, GoogleCopyView> googleCopies = new Dictionary<Guid, GoogleCopyView>();

    /// <summary>Whether the presentations of the list changed or left Google, and whether the account can be read.</summary>
    private GoogleFileChecks googleChecks = new(GoogleReach.Ready, new Dictionary<string, GoogleFileCheck>());

    /// <summary>The settings posted in the window of a Google Slides content, when one was refused.</summary>
    private GooglePagesSettings? postedGoogle;

    [Inject]
    private IGoogleFiles GoogleFiles { get; set; } = null!;

    [Inject]
    private GooglePagesEditor GoogleContents { get; set; } = null!;

    /// <summary>The file just picked in Google's window, ticked in the add window; several ids with « , » between them for Google Drive.</summary>
    [SupplyParameterFromQuery(Name = "file")]
    private string? GoogleFileId { get; set; }

    /// <summary>How many files picked in Google's window could not be read.</summary>
    [SupplyParameterFromQuery(Name = "refused")]
    private int GoogleRefused { get; set; }

    private async Task ReadGoogleCopiesAsync()
    {
        var slides = view?.Contents.Select(c => c.GooglePages).OfType<GooglePagesSettings>().ToList() ?? [];
        var drive = view?.Contents.SelectMany(c => c.GoogleDrive?.Files ?? []).ToList() ?? [];
        if (slides.Count > 0 || drive.Count > 0)
        {
            googleCopies = await GoogleFiles.FindCopiesAsync(slides.Select(s => s.CopyId).Concat(slides.Select(s => s.UpdateId).Concat(drive.Select(f => f.Awaited)).OfType<Guid>()));
            googleChecks = await GoogleFiles.CheckAsync(slides.Select(s => s.FileId).Concat(drive.Select(f => f.FileId)));
            await ReadZoneAsync();
        }
    }

    /// <summary>The presentations the company chose, when the add window of Google Slides or Google Sheets is open.</summary>
    private async Task ReadGoogleFilesAsync()
    {
        if (GoogleWords.KindOf(AddApp) is { } kind && enabledApps.Contains(AddApp!))
        {
            googleFiles = await GoogleFiles.ListAsync(kind);
            googleUses = kind == GoogleFileKind.Sheets ? await SheetContents.UsesAsync() : kind == GoogleFileKind.Drive ? await DriveContents.UsesAsync() : await GoogleContents.UsesAsync(AddApp!);
            await ReadZoneAsync();
        }
    }

    private async Task ReadZoneAsync() =>
        canvaZone = (await Organizations.CurrentAsync())?.TimeZone is { } zoneId && TimeZoneInfo.TryFindSystemTimeZoneById(zoneId, out var found) ? found : TimeZoneInfo.Utc;

    /// <summary>The files picked in Google's window join those of the company; the add window comes back with the first one ticked (rule 122), or with all of them for Google Drive (rule 130).</summary>
    private async Task KeepGoogleAsync()
    {
        if (GoogleWords.KindOf(AddApp) is not { } kind)
        {
            return;
        }

        var chosen = await GoogleFiles.KeepAsync(kind, (Form("FileIds") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries));
        if (chosen.Reach == GoogleReach.Down)
        {
            dialogError = GoogleText["PickDown"].Value;
            return;
        }

        Navigation.NavigateTo($"{Back}?add={AddApp}" + (Content is { } changing ? $"&content={changing}" : "") + (Position is { } at ? $"&at={at}" : "")
            + (chosen.Kept is [var first, ..] ? $"&file={Uri.EscapeDataString(kind == GoogleFileKind.Drive ? string.Join(',', chosen.Kept) : first)}" : "") + (chosen.Refused > 0 ? $"&refused={chosen.Refused}" : ""));
    }

    /// <summary>« Ajouter à la liste » or « Utiliser cette présentation »: refused under the window when nothing is chosen or Google refuses.</summary>
    private async Task PickGoogleAsync()
    {
        if (AddApp == Applications.GoogleDrive)
        {
            await PickDriveAsync();
            return;
        }

        var chosen = Form("FileId");
        if (string.IsNullOrWhiteSpace(chosen))
        {
            dialogError = GoogleText.Of(GoogleWords.KindOf(AddApp) ?? GoogleFileKind.Slides, "NothingChosen").Value;
            return;
        }

        if (AddApp == Applications.GoogleSheets)
        {
            await AddSheetAsync(chosen);
            return;
        }

        var changing = Content is { } contentId && view?.Contents.Any(c => c.Id == contentId && c.Application == AddApp) == true ? Content : null;
        await AfterGoogleAsync(await GoogleContents.AddAsync(Id, PostedVersion, AddApp!, chosen, Position - 1, changing, PreviewFormat.Of(view!.Screens) == PreviewFormats.Portrait),
            changing is null ? "?done=Added" : "?done=Saved", "", GoogleWords.KindOf(AddApp) ?? GoogleFileKind.Slides);
    }

    /// <summary>
    /// The window of a Google Slides or Google Docs content: « Retirer de la liste », « Enregistrer », or « Mettre à jour depuis Google », which keeps the
    /// settings first. A refused setting is told under its field and nothing is saved.
    /// </summary>
    private async Task SaveGoogleAsync(ContentView content)
    {
        var act = Form("act");
        if (act == "remove")
        {
            var removed = await Editor.RemoveAsync(Id, content.Id, PostedVersion);
            if (removed == PlaylistOutcome.Done)
            {
                await GoogleContents.TidyAsync();
            }

            await AfterAsync(removed, "?done=Removed");
            return;
        }

        GooglePagesSettings settings;
        if (content.GoogleDocs is { } document)
        {
            (settings, contentErrors) = GoogleDocsForm.Read(Form, document);
        }
        else
        {
            (settings, contentErrors) = GoogleSlidesForm.Read(Form, Many, content.GoogleSlides!);
        }

        postedGoogle = settings;
        if (contentErrors.Count > 0)
        {
            return;
        }

        if (act != "update")
        {
            await AfterAsync(await GoogleContents.SaveAsync(Id, content.Id, PostedVersion, settings), "?done=Saved");
            return;
        }

        await AfterGoogleAsync(await GoogleContents.UpdateAsync(Id, content.Id, PostedVersion, settings), $"?content={content.Id}", "Update", GoogleBadges.KindOf(settings));
    }

    /// <summary>Back to the list once done; what Google refused is told in the window, with the words of <paramref name="act"/> when Google does not answer.</summary>
    private async Task AfterGoogleAsync(GoogleAddOutcome outcome, string query, string act, GoogleFileKind kind = GoogleFileKind.Slides)
    {
        switch (outcome)
        {
            case GoogleAddOutcome.Done or GoogleAddOutcome.NotFound or GoogleAddOutcome.Changed:
                await AfterAsync(outcome switch { GoogleAddOutcome.Done => PlaylistOutcome.Done, GoogleAddOutcome.NotFound => PlaylistOutcome.NotFound, _ => PlaylistOutcome.Changed }, query);
                break;
            case GoogleAddOutcome.Unreachable:
                dialogError = GoogleText[act + "Unreachable"].Value;
                break;
            default:
                dialogError = GoogleText.Of(kind, outcome.ToString()).Value;
                break;
        }
    }
}
