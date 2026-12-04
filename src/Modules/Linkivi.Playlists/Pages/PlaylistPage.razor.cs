using Linkivi.Ui;
using Linkivi.Media.Contracts;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;

namespace Linkivi.Playlists.Pages;

/// <summary>The page of a playlist: its contents, the add window, the window of a content, rename and delete (spec listes.md; applications.md).</summary>
public partial class PlaylistPage
{
    private PlaylistView? view;
    private IReadOnlyList<MediaSummary> library = [];
    private IReadOnlyList<Compositions.CompositionCard> compositions = [];

    /// <summary>After an import the whole library is shown, so that the new file, chosen, can be seen and added.</summary>
    private bool searchCleared;
    private int defaultSeconds;
    private string? error;
    private string? dialogError;
    private string? notice;
    private bool stale;
    private Guid? chosen;
    private IReadOnlyDictionary<string, ContentError> contentErrors = new Dictionary<string, ContentError>();

    [Parameter]
    public Guid Id { get; set; }

    [CascadingParameter]
    private HttpContext? Http { get; set; }

    [SupplyParameterFromQuery(Name = "add")]
    private string? AddApp { get; set; }

    /// <summary>Where the media goes, from 1, when an application was dropped into the list.</summary>
    [SupplyParameterFromQuery(Name = "at")]
    private int? At { get; set; }

    [SupplyParameterFromQuery(Name = "q")]
    private string? Search { get; set; }

    /// <summary>In the window of the Composition application: « landscape » or « portrait ».</summary>
    [SupplyParameterFromQuery(Name = "format")]
    private string? PickFormat { get; set; }

    [SupplyParameterFromQuery(Name = "content")]
    private Guid? Content { get; set; }

    /// <summary>With <see cref="Content"/>: the add window changes the media of that content (applications.md, rule 10).</summary>
    [SupplyParameterFromQuery(Name = "change")]
    private bool Change { get; set; }

    [SupplyParameterFromQuery(Name = "rename")]
    private bool Rename { get; set; }

    [SupplyParameterFromQuery(Name = "delete")]
    private bool Delete { get; set; }

    /// <summary>« Saved » or « Added »: the message shown at the top after a change.</summary>
    [SupplyParameterFromQuery(Name = "done")]
    private string? Done { get; set; }

    private ContentView? Opened => view?.Contents.FirstOrDefault(c => c.Id == Content);

    /// <summary>The content whose media is being changed.</summary>
    private ContentView? Changed => Change ? Opened : null;

    private MediaType AddType => (Changed?.Application ?? AddApp) == Applications.Video ? MediaType.Video : MediaType.Image;

    private bool Add
    {
        get => !string.IsNullOrEmpty(AddApp);
        set => AddApp = value ? AddApp : null;
    }

    private int? Position => view is null || At is not { } at || at < 1 || at > view.Contents.Count ? null : at;

    private string Back => $"/playlists/{Id}";

    private uint PostedVersion => uint.TryParse(Form("Input.Version"), out var version) ? version : 0;

    private IReadOnlyList<string> enabledApps = [];

    /// <summary>The step of « Pour commencer » the message proposes after an addition (spec accueil.md, rule 15).</summary>
    private StartStep? next;

    protected override async Task OnInitializedAsync()
    {
        if (!Access.CanView)
        {
            Navigation.NavigateTo("/organizations");
            return;
        }

        view = await Playlists.FindAsync(Id);
        if (view is not null && Done == "Added")
        {
            next = await Start.NextAsync();
        }

        if (view is null || !Access.CanEdit)
        {
            return;
        }

        if (Opened is { IsComposition: true } composition)
        {
            Navigation.NavigateTo($"/compositions/{composition.CompositionId}?playlist={Id}");
            return;
        }

        defaultSeconds = (await Organizations.CurrentAsync())?.DefaultContentSeconds ?? 10;
        enabledApps = await Apps.EnabledAsync();
        if (Add && !enabledApps.Contains(AddApp!))
        {
            AddApp = null;
        }

        if (AddApp == Applications.Composition)
        {
            compositions = await Compositions.ListAsync();
        }
        else if (Add || Changed is not null)
        {
            library = await Library.ListAsync(Search, 120, AddType);
            chosen = Changed?.MediaId;
        }
    }

    private string? Form(string key) => Http?.Request.HasFormContentType == true && Http.Request.Form.TryGetValue(key, out var value) ? value.ToString() : null;

    private string? PostedField(string key) => Form(key);

    private async Task ActAsync(Guid contentId)
    {
        var outcome = Form("act") switch
        {
            "move" when int.TryParse(Form("position"), out var position) => await Editor.MoveToAsync(Id, contentId, PostedVersion, position),
            "duration" => await DurationAsync(contentId),
            "remove" => await Editor.RemoveAsync(Id, contentId, PostedVersion),
            _ => PlaylistOutcome.Changed,
        };
        if (outcome is { } done)
        {
            await AfterAsync(done, Form("act") == "duration" ? "?done=Saved" : "");
        }
    }

    /// <summary>The duration of an image changed in its row (rule 2); null when it is refused, the reason at the top.</summary>
    private async Task<PlaylistOutcome?> DurationAsync(Guid contentId)
    {
        if (view?.Contents.FirstOrDefault(c => c.Id == contentId) is not { IsVideo: false } content)
        {
            return PlaylistOutcome.NotFound;
        }

        if (!DurationText.TryParse(Form("Duration"), out var seconds) || seconds is < Applications.MinSeconds or > Applications.MaxSeconds)
        {
            error = T["DurationInvalid"].Value;
            return null;
        }

        return await Editor.SetDurationAsync(Id, contentId, PostedVersion, seconds);
    }

    /// <summary>The media chosen is added as a new content, or becomes the media of the content being changed (rules 2 and 10).</summary>
    private async Task PickAsync()
    {
        chosen = Guid.TryParse(Form("MediaId"), out var mediaId) ? mediaId : null;
        if (Changed is { } content)
        {
            await AfterAsync(await Editor.ReplaceMediaAsync(Id, content.Id, PostedVersion, chosen), $"?content={content.Id}");
            return;
        }

        await AfterAsync(await Editor.AddMediaAsync(Id, PostedVersion, AddType, chosen, Position - 1), "?done=Added");
    }

    /// <summary>The composition chosen joins the list, where the application was dropped or at the end (compositions.md, rule 1 quinquies).</summary>
    private async Task PickCompositionAsync()
    {
        if (!Guid.TryParse(Form("CompositionId"), out var composition))
        {
            dialogError = T["NothingChosenComposition"].Value;
            compositions = await Compositions.ListAsync();
            return;
        }

        await AfterAsync(await Compositions.AddToPlaylistAsync(composition, Id, Position - 1), "?done=Added");
    }

    /// <summary>A file imported from the add window joins the library and becomes the choice.</summary>
    private async Task ImportAsync()
    {
        var files = Http?.Request.HasFormContentType == true ? Http.Request.Form.Files.Where(f => f.Name == "files" && f.Length > 0).ToList() : [];
        if (files.Count is 0 or > ImportLimits.MaxFiles)
        {
            dialogError = files.Count == 0 ? T["ChooseFiles"].Value : T["ImportTooMany", ImportLimits.MaxFiles].Value;
            return;
        }

        var results = await Library.ImportAsync(files.Select(f => new UploadedFile(f.FileName, f.Length, f.OpenReadStream)).ToList());
        var refused = results.Where(r => r.Refusal is not null).Select(r => r.FileName).ToList();
        dialogError = refused.Count > 0 ? T["ImportRefused", string.Join(", ", refused)].Value : null;
        searchCleared = true;
        library = await Library.ListAsync(null, 120, AddType);
        var shown = library.Select(m => m.Id).ToHashSet();
        var taken = results.Where(r => r.Id is not null).ToList();
        chosen = taken.Select(r => r.Id!.Value).FirstOrDefault(shown.Contains) is var first && first != Guid.Empty ? first : chosen;
        var waiting = taken.Where(r => !shown.Contains(r.Id!.Value)).Select(r => r.FileName).ToList();
        notice = waiting.Count > 0 ? T["ImportConverting", string.Join(", ", waiting)].Value : null;
    }

    /// <summary>« Remove », or the settings read by <see cref="ContentForm"/>: saved only when none is refused (rule 11).</summary>
    private async Task SaveContentAsync(ContentView content)
    {
        if (Form("act") == "remove")
        {
            await AfterAsync(await Editor.RemoveAsync(Id, content.Id, PostedVersion), "");
            return;
        }

        var read = ContentForm.Read(Form, content.Application, content.Settings, content.VideoLength);
        if (read.Errors.Count > 0)
        {
            contentErrors = read.Errors;
            return;
        }

        await AfterAsync(await Editor.SaveAsync(Id, content.Id, PostedVersion, read.Settings, read.DurationSeconds), "?done=Saved");
    }

    private async Task RenameAsync() => await AfterAsync(await Playlists.RenameAsync(Id, Form("Input.Name"), PostedVersion), "");

    private async Task DeleteAsync()
    {
        var outcome = await Playlists.DeleteAsync(Id);
        if (outcome == PlaylistOutcome.Done)
        {
            Navigation.NavigateTo("/playlists?done=Deleted");
            return;
        }

        await AfterAsync(outcome, "");
    }

    /// <summary>Back to the playlist after a change; otherwise the reason, in the window or at the top of the page.</summary>
    private async Task AfterAsync(PlaylistOutcome outcome, string query)
    {
        if (outcome == PlaylistOutcome.Done)
        {
            Navigation.NavigateTo(Back + query);
            return;
        }

        var text = outcome switch
        {
            PlaylistOutcome.NameMissing => T["NameMissing"].Value,
            PlaylistOutcome.NameTooLong => T["NameTooLong", Playlist.NameMaxLength].Value,
            PlaylistOutcome.NothingChosen => T["NothingChosen"].Value,
            PlaylistOutcome.InUse => T["InUseRefused"].Value,
            PlaylistOutcome.NotFound when view is null => T["GoneText"].Value,
            _ => T["Changed"].Value,
        };
        if (outcome is PlaylistOutcome.NameMissing or PlaylistOutcome.NameTooLong or PlaylistOutcome.NothingChosen)
        {
            dialogError = text;
            return;
        }

        (Add, Content, Change, Rename, Delete) = (false, null, false, false, false);
        stale = outcome is PlaylistOutcome.Changed or PlaylistOutcome.NotFound;
        error = text;
        view = await Playlists.FindAsync(Id);
    }
}
