using Linkivi.Ui;
using Linkivi.Media.Contracts;
using Microsoft.AspNetCore.Components;
using Linkivi.Feeds.Contracts;
using Microsoft.AspNetCore.Http;

namespace Linkivi.Playlists.Pages;

/// <summary>The page of a playlist: its contents, the add window, the window of a content, rename and delete (spec listes.md; applications.md).</summary>
public partial class PlaylistPage
{
    private PlaylistView? view;

    /// <summary>The parts of scenes that play this list (compositions.md, rule 2 quater).</summary>
    private IReadOnlyList<(string Scene, int Part, int W, int H)> parts = [];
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

    /// <summary>The settings of a slideshow as posted, when one was refused, so that nothing set is lost.</summary>
    private SlideshowSettings? postedSlides;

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

    /// <summary>With <see cref="Content"/>: the add window adds media to that slideshow (applications.md, rule 34).</summary>
    [SupplyParameterFromQuery(Name = "append")]
    private bool Append { get; set; }

    /// <summary>With <see cref="Change"/> on a slideshow: the media of it that the add window replaces (applications.md, rule 40 bis).</summary>
    [SupplyParameterFromQuery(Name = "slide")]
    private Guid? Slide { get; set; }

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

    /// <summary>The slideshow that gets more media.</summary>
    private ContentView? Appended => Append && Opened is { IsSlideshow: true } slideshow ? slideshow : null;

    private MediaType AddType => (Changed?.Application ?? Appended?.Application ?? AddApp) is Applications.Video or Applications.VideoSlides ? MediaType.Video : MediaType.Image;

    /// <summary>A slideshow takes several media, in the order they are chosen.</summary>
    private bool Several => Appended is not null || Applications.IsSlideshow(AddApp ?? "");

    private bool Add
    {
        get => !string.IsNullOrEmpty(AddApp);
        set => AddApp = value ? AddApp : null;
    }

    private int? Position => view is null || At is not { } at || at < 1 || at > view.Contents.Count ? null : at;

    private string Back => $"/playlists/{Id}";

    private uint PostedVersion => uint.TryParse(Form("Input.Version"), out var version) ? version : 0;

    private IReadOnlyList<string> enabledApps = [];

    private IReadOnlyList<string> lockedApps = [];

    private IReadOnlyDictionary<string, DateTimeOffset> feedsDown = new Dictionary<string, DateTimeOffset>();

    /// <summary>Since when the forecast of each place of the list fails, by key (applications.md, rule 75).</summary>
    private IReadOnlyDictionary<string, DateTimeOffset> weatherDown = new Dictionary<string, DateTimeOffset>();

    /// <summary>The step of « Pour commencer » the message proposes after an addition (spec accueil.md, rule 15).</summary>
    private StartStep? next;

    protected override async Task OnInitializedAsync()
    {
        if (!Access.CanView)
        {
            Navigation.NavigateTo("/organizations");
            return;
        }

        await FolderLabels.ReadAsync();
        if (Slide is { } opened)
        {
            Slide = (await Picked.ArrivedAsync([opened])).GetValueOrDefault(opened, opened);
        }

        view = await Playlists.FindAsync(Id);
        feedsDown = Feeds.Failing(view?.Contents.Select(c => c.Rss?.Address).OfType<string>() ?? []);
        weatherDown = Weather.Failing(view?.Contents.Select(c => c.Weather?.Place?.Key).OfType<string>() ?? []);
        if (view?.Contents.Any(c => c.IsComposition) == true)
        {
            parts = (await SceneContents.ListAsync())
                .SelectMany(s => s.PartPlaylists.Select((list, index) => (List: list, Scene: s.Name, Part: index + 1, Size: s.PartSize(index))))
                .Where(p => p.List == Id)
                .Select(p => (p.Scene, p.Part, p.Size.W, p.Size.H))
                .ToList();
        }
        if (view is not null && Done == "Added")
        {
            next = await Start.NextAsync();
        }

        if (AddApp == Applications.Weather || Opened is { IsWeather: true })
        {
            zone = (await Organizations.CurrentAsync())?.TimeZone;
        }

        if (Opened is { IsRss: true, Rss: { } rss } && !HttpMethods.IsPost(Http?.Request.Method ?? ""))
        {
            rssCheck = await Feeds.LatestAsync(rss.Address) is { } news ? new FeedCheck(FeedStatus.Found, news) : new FeedCheck(FeedStatus.Unreachable);
        }

        await ReadCanvaExportsAsync();
        await ReadGoogleCopiesAsync();
        await ReadSheetsAsync();
        await ReadImmichCopiesAsync();
        await ReadLinksAsync();
        await ReadBlockedPagesAsync();
        if (view is null || !Access.CanEdit)
        {
            return;
        }

        if (Opened is { IsComposition: true } composition)
        {
            Navigation.NavigateTo($"/compositions/{composition.CompositionId}?playlist={Id}");
            return;
        }

        if (Opened is { IsScene: true } scene)
        {
            Navigation.NavigateTo($"/scenes?open={scene.SceneId}");
            return;
        }

        defaultSeconds = (await Organizations.CurrentAsync())?.DefaultContentSeconds ?? 10;
        var enabled = await Apps.EnabledAsync();
        var locked = await Apps.LockedAsync();
        lockedApps = enabled.Where(locked.Contains).ToList();
        enabledApps = enabled.Where(a => !locked.Contains(a)).ToList();
        if (Add && AddApp != Applications.Scene && !enabledApps.Contains(AddApp!))
        {
            AddApp = null;
        }

        await ReadCanvaDesignsAsync();
        await ReadGoogleFilesAsync();
        await ReadImmichAlbumsAsync();

        if (AddApp == Applications.Composition)
        {
            compositions = await Compositions.ListAsync();
        }
        else if (AddApp == Applications.Scene)
        {
            sceneChoices = await SceneContents.ListAsync();
        }
        else if (AddApp == Applications.HtmlPage)
        {
            htmlCards = await HtmlLibrary.ListAsync();
        }
        else if (AddApp is not (Applications.Rss or Applications.Weather or Applications.Canva or Applications.GoogleSlides or Applications.GoogleSheets or Applications.GoogleDocs or Applications.GoogleDrive or Applications.Immich or Applications.HtmlPage) && (Add || Changed is not null || Appended is not null))
        {
            library = await Library.ListAsync(Search, 120, AddType);
            chosen = Replaced;
            await ReadSourcesAsync();
        }
    }

    private string? Form(string key) => Http?.Request.HasFormContentType == true && Http.Request.Form.TryGetValue(key, out var value) ? value.ToString() : null;

    private string? PostedField(string key) => Form(key);

    private IReadOnlyList<string> Many(string key) =>
        Http?.Request.HasFormContentType == true && Http.Request.Form.TryGetValue(key, out var values) ? values.OfType<string>().ToList() : [];

    private async Task ActAsync(Guid contentId)
    {
        var acted = view?.Contents.FirstOrDefault(c => c.Id == contentId);
        if (acted is not null && Form("act") == "retry" && await ActOnSourceAsync(acted, "retry"))
        {
            return;
        }

        var outcome = Form("act") switch
        {
            "move" when int.TryParse(Form("position"), out var position) => await Editor.MoveToAsync(Id, contentId, PostedVersion, position),
            "duration" => await DurationAsync(contentId),
            "remove" => await Editor.RemoveAsync(Id, contentId, PostedVersion),
            _ => PlaylistOutcome.Changed,
        };
        if (outcome is { } done)
        {
            await TidySourcesAsync(done, acted);
            await AfterAsync(done, Form("act") switch { "duration" => "?done=Saved", "remove" => "?done=Removed", _ => "" });
        }
    }

    /// <summary>The duration of an image changed in its row (rule 2); null when it is refused, the reason at the top.</summary>
    private async Task<PlaylistOutcome?> DurationAsync(Guid contentId)
    {
        if (view?.Contents.FirstOrDefault(c => c.Id == contentId) is not { IsVideo: false, IsSlideshow: false, IsRss: false, IsCanva: false, GooglePages: null, IsGoogleSheets: false, IsGoogleDrive: false, IsImmich: false } content)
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

    /// <summary>« Remove », or the settings read by <see cref="ContentForm"/>: saved only when none is refused (rule 11).</summary>
    private async Task SaveContentAsync(ContentView content)
    {
        if (Form("act") == "remove")
        {
            var removed = await Editor.RemoveAsync(Id, content.Id, PostedVersion);
            await TidySourcesAsync(removed, content);
            await AfterAsync(removed, "?done=Removed");
            return;
        }

        if (content.IsSlideshow)
        {
            await SaveSlideshowAsync(content);
            return;
        }

        var read = ContentForm.Read(Form, content.Application, content.Settings, content.VideoLength);
        if (read.Errors.Count > 0)
        {
            contentErrors = read.Errors;
            return;
        }

        var saved = await Editor.SaveAsync(Id, content.Id, PostedVersion, read.Settings, read.DurationSeconds);
        if (saved == PlaylistOutcome.Done)
        {
            await PickedCopies.JoinAsync([read.Settings.MediaId]);
        }

        if (saved != PlaylistOutcome.Done || !await ActOnSourceAsync(content, Form("act") ?? ""))
        {
            await AfterAsync(saved, "?done=Saved");
        }
    }

    /// <summary>The slideshow's settings and slides, saved only when none is refused; « Ajouter » then opens the add window (rules 34 to 37).</summary>
    private async Task SaveSlideshowAsync(ContentView content)
    {
        var type = content.Application == Applications.VideoSlides ? MediaType.Video : MediaType.Image;
        var posted = await PostedSlides.ReadAsync(Picked, Form, Many);
        var lengths = await Slideshows.UsableAsync(posted.Media, type);
        var read = SlideshowForm.Read(posted.Field, posted.Fields, content.Application, lengths, content.Slides ?? new SlideshowSettings());
        if (read.Errors.Count > 0)
        {
            contentErrors = read.Errors;
            postedSlides = read.Settings;
            return;
        }

        var outcome = await Slideshows.SaveAsync(Id, content.Id, PostedVersion, read.Settings, read.TotalSeconds);
        if (outcome == PlaylistOutcome.Done)
        {
            await PickedCopies.JoinAsync(posted.Media);
        }

        var act = Form("act") ?? "";
        if (outcome == PlaylistOutcome.Done && await ActOnSourceAsync(content, act))
        {
            return;
        }

        await TidySourcesAsync(outcome, content);
        await AfterAsync(outcome, act == "addmore" ? $"?content={content.Id}&append=true"
            : act.StartsWith("change:", StringComparison.Ordinal) && Guid.TryParse(act["change:".Length..], out var slide) ? $"?content={content.Id}&change=true&slide={posted.Of(slide)}"
            : "?done=Saved");
    }

    /// <summary>The slides of a slideshow window: as posted when a setting was refused, so that the order and the settings are not lost.</summary>
    private IReadOnlyList<SlideClip> SlidesOf(ContentView content)
    {
        if (postedSlides is null)
        {
            return content.Clips;
        }

        var known = content.Clips.ToDictionary(c => c.Media.MediaId);
        return postedSlides.Media.Where(m => known.ContainsKey(m.MediaId)).Select(m => known[m.MediaId] with { Media = m }).ToList();
    }

    private async Task RenameAsync() => await AfterAsync(await Playlists.RenameAsync(Id, Form("Input.Name"), PostedVersion), "");

    private async Task DeleteAsync()
    {
        var outcome = await Playlists.DeleteAsync(Id);
        if (outcome == PlaylistOutcome.Done)
        {
            await PickedCopies.TidyAsync();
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
            PlaylistOutcome.TooLong => T["SlideshowTooLongRefused"].Value,
            PlaylistOutcome.InUse => T["InUseRefused"].Value,
            PlaylistOutcome.NotFound when view is null => T["GoneText"].Value,
            _ => T["Changed"].Value,
        };
        if (outcome is PlaylistOutcome.NameMissing or PlaylistOutcome.NameTooLong or PlaylistOutcome.NothingChosen or PlaylistOutcome.TooLong)
        {
            dialogError = text;
            return;
        }

        stale = outcome is PlaylistOutcome.Changed or PlaylistOutcome.NotFound;
        await RefuseAsync(text);
    }

    /// <summary>The window closes and the reason shows at the top of the list, read again.</summary>
    private async Task RefuseAsync(string text)
    {
        (Add, Content, Change, Append, Rename, Delete, Slide) = (false, null, false, false, false, false, null);
        error = text;
        view = await Playlists.FindAsync(Id);
    }
}
