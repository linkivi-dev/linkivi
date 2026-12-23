using Linkivi.Canva.Contracts;
using Microsoft.AspNetCore.Components;

namespace Linkivi.Playlists.Pages;

/// <summary>The add window of the Canva application and the Canva contents of the list (applications.md, rules 88 to 93; ADR 0036).</summary>
public partial class PlaylistPage
{
    private CanvaDesignList canvaDesigns = new(CanvaReach.Ready, []);

    /// <summary>The exports of the Canva contents of the list, for their progress and their problems.</summary>
    private IReadOnlyDictionary<Guid, CanvaExportView> canvaExports = new Dictionary<Guid, CanvaExportView>();

    private TimeZoneInfo canvaZone = TimeZoneInfo.Utc;

    /// <summary>Whether the designs of the list changed or left Canva, and whether the account can be read (rules 92 and 94).</summary>
    private CanvaDesignChecks canvaChecks = new(CanvaReach.Ready, new Dictionary<string, CanvaDesignCheck>());

    /// <summary>The settings posted in the window of a Canva content, when one was refused.</summary>
    private CanvaSettings? postedCanva;

    [Inject]
    private ICanvaDesigns CanvaDesigns { get; set; } = null!;

    [Inject]
    private CanvaEditor CanvaContents { get; set; } = null!;

    /// <summary>The Canva content whose export the window « Préparation » follows (rule 102).</summary>
    [SupplyParameterFromQuery(Name = "prepare")]
    private Guid? Prepare { get; set; }

    private ContentView? Preparing => view?.Contents.FirstOrDefault(c => c.Id == Prepare && c.IsCanva);

    /// <summary>The Canva and Google contents of the list whose first pages are not there yet (rules 102 and 123): they are not on the screens.</summary>
    private int FirstPreparations => view?.Contents.Count(c =>
        (c.Canva is { ExportedAt: null } canva && CanvaState.Of(canva, canvaExports, canvaChecks).Running(canva) is not null)
        || (c.GooglePages is { CopiedAt: null } google && GoogleState.Of(google, googleCopies, googleChecks).Running(google) is not null)
        || (c.GoogleDrive is { CopiedAt: null } drive && new DriveState(drive, googleCopies, googleChecks).Following.Count > 0)
        || SourceWords.Followed(c).Any(f => f.Waiting)) ?? 0;

    /// <summary>In the add window of Canva: « presentation », « video » or « other ».</summary>
    [SupplyParameterFromQuery(Name = "type")]
    private string? CanvaType { get; set; }

    /// <summary>The exports of the list's Canva contents, first ones and updates, and what Canva says of their designs.</summary>
    private async Task ReadCanvaExportsAsync()
    {
        var canva = view?.Contents.Select(c => c.Canva).OfType<CanvaSettings>().ToList() ?? [];
        if (canva.Count > 0)
        {
            canvaExports = await CanvaDesigns.FindExportsAsync(canva.Select(c => c.ExportId).Concat(canva.Select(c => c.UpdateId).OfType<Guid>()));
            canvaChecks = await CanvaDesigns.CheckAsync(canva.Select(c => c.DesignId));
            await ReadZoneAsync();
        }
    }

    /// <summary>In the add window of Canva: the folder open (rule 100), its ids from the top with « / » between them, « root » for the top.</summary>
    [SupplyParameterFromQuery(Name = "folder")]
    private string? CanvaFolderPath { get; set; }

    /// <summary>
    /// The designs of the account, when the add window of Canva is open: by folder (rule 100), or every design for a search or a type, which
    /// look in all the designs.
    /// </summary>
    private async Task ReadCanvaDesignsAsync()
    {
        if (AddApp == Applications.Canva && Access.CanEdit && enabledApps.Contains(Applications.Canva))
        {
            canvaDesigns = string.IsNullOrWhiteSpace(Search) && CanvaType is null
                ? await CanvaDesigns.BrowseAsync(CanvaFolderPath)
                : await CanvaDesigns.ListAsync(Search);
        }
    }

    /// <summary>
    /// « Ajouter ce design »: refused under the window when no design or no « Type de contenu » is chosen (rule 99; a design Canva gives as a
    /// video needs none), the design is gone, too long or Canva does not answer.
    /// </summary>
    private async Task PickCanvaAsync()
    {
        var chosen = Form("DesignId");
        if (string.IsNullOrWhiteSpace(chosen))
        {
            dialogError = CanvaText["NothingChosen"].Value;
            return;
        }

        var listed = canvaDesigns.Designs.FirstOrDefault(d => d.Id == chosen);
        var mode = CanvaForm.AnimatedOf(Form(CanvaForm.ModeField));
        if (mode is null && listed is not { Kind: CanvaDesignKind.Video })
        {
            dialogError = CanvaText["NoMode"].Value;
            return;
        }

        var animated = mode ?? true;
        if (listed is not null && CanvaEditor.Refusal(new CanvaSettings
        {
            IsVideo = ICanvaDesigns.AsVideo(listed, animated),
            PageCount = listed.Pages,
            SecondsPerPage = defaultSeconds,
        }) is { } refused)
        {
            dialogError = CanvaText[refused.ToString()].Value;
            return;
        }

        var changing = Content is { } contentId && view?.Contents.Any(c => c.Id == contentId && c.IsCanva) == true ? Content : null;
        var (outcome, _, placed) = await CanvaContents.AddAsync(Id, PostedVersion, chosen, Position - 1, changing, animated);
        switch (outcome)
        {
            case CanvaAddOutcome.Done:
                Navigation.NavigateTo($"{Back}?prepare={placed}");
                break;
            case CanvaAddOutcome.Unreachable or CanvaAddOutcome.Gone or CanvaAddOutcome.TooMany or CanvaAddOutcome.TooLong:
                dialogError = CanvaText[outcome.ToString()].Value;
                break;
            default:
                await AfterAsync(outcome == CanvaAddOutcome.NotFound ? PlaylistOutcome.NotFound : PlaylistOutcome.Changed, "");
                break;
        }
    }

    /// <summary>
    /// The window of a Canva content (rules 89 to 94 and 99): « Retirer de la liste », « Enregistrer », or « Mettre à jour depuis Canva », which
    /// keeps the settings first; « Enregistrer » after « Image fixe » / « Animé » changed exports again too. A refused setting is told under its
    /// field and nothing is saved.
    /// </summary>
    private async Task SaveCanvaAsync(ContentView content)
    {
        var act = Form("act");
        if (act == "remove")
        {
            var removed = await Editor.RemoveAsync(Id, content.Id, PostedVersion);
            if (removed == PlaylistOutcome.Done)
            {
                await CanvaContents.TidyAsync();
            }

            await AfterAsync(removed, "?done=Removed");
            return;
        }

        var read = CanvaForm.Read(Form, Many, content.Canva!);
        if (read.Errors.Count > 0)
        {
            contentErrors = read.Errors;
            postedCanva = read.Settings;
            return;
        }

        if (act != "update" && read.Settings.AnimatedShown == content.Canva!.AnimatedShown)
        {
            await AfterAsync(await CanvaContents.SaveAsync(Id, content.Id, PostedVersion, read.Settings), "?done=Saved");
            return;
        }

        var (outcome, _) = await CanvaContents.UpdateAsync(Id, content.Id, PostedVersion, read.Settings);
        switch (outcome)
        {
            case CanvaAddOutcome.Done:
                Navigation.NavigateTo($"{Back}?prepare={content.Id}");
                break;
            case CanvaAddOutcome.Unreachable or CanvaAddOutcome.Gone or CanvaAddOutcome.TooMany or CanvaAddOutcome.TooLong:
                postedCanva = read.Settings;
                dialogError = CanvaText[outcome == CanvaAddOutcome.Unreachable ? "UpdateUnreachable" : outcome.ToString()].Value;
                break;
            default:
                await AfterAsync(outcome == CanvaAddOutcome.NotFound ? PlaylistOutcome.NotFound : PlaylistOutcome.Changed, "");
                break;
        }
    }
}
