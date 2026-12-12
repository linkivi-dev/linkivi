using Linkivi.Feeds.Contracts;
using Linkivi.Screens.Pages.Widgets;
using Linkivi.Screens.Scenes;
using Linkivi.Screens.Widgets;
using Linkivi.Ui;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;

namespace Linkivi.Screens.Pages.Scenes;

/// <summary>The page Scènes and the window of a scene (scenes.md, rules 3 to 9, 12 and 16).</summary>
public sealed partial class ScenesPage
{
    private IReadOnlyList<SceneRow> scenes = [];
    private IReadOnlyList<SceneRow> shown = [];
    private FilterQuery query = null!;
    private SceneOptions? options;
    private SceneForm? form;
    private IReadOnlyList<ScreenWidget> sceneWidgets = [];
    private FeedCheck? widgetFeed;
    private bool widgetsTab;
    private DateTimeOffset now;
    private TimeZoneInfo zone = TimeZoneInfo.Utc;
    private string? error;

    /// <summary>Scenes are not in the offer (facturation.md, rule 3): the page presents them instead.</summary>
    private bool locked;
    private string? nameError;
    private string? dialogError;
    private string? deleteRefused;

    [CascadingParameter]
    private HttpContext? Http { get; set; }

    [SupplyParameterFromQuery(Name = "open")]
    private Guid? OpenId { get; set; }

    [SupplyParameterFromQuery(Name = "new")]
    private bool New { get; set; }

    [SupplyParameterFromQuery(Name = "delete")]
    private Guid? DeleteId { get; set; }

    /// <summary>« Déplacer vers… » from the window of a scene (interface.md, rule 22).</summary>
    [SupplyParameterFromQuery(Name = "move")]
    private Guid? Move { get; set; }

    [SupplyParameterFromQuery(Name = "tab")]
    private string? Tab { get; set; }

    [SupplyParameterFromQuery(Name = "w")]
    private string? Picked { get; set; }

    /// <summary>« Saved », « SavedPending », « Created », « Duplicated » or « Deleted ».</summary>
    [SupplyParameterFromQuery(Name = "done")]
    private string? Done { get; set; }

    private WidgetKind? SelectedWidget => WidgetForm.Kind(Form("widget-selected")) ?? WidgetForm.Kind(Picked);

    private string? DoneText => Done is "Saved" or "SavedPending" or "Created" or "Duplicated" or "Deleted" ? T["Done" + Done].Value : null;

    private string CountText => AtRoot && folderCards.Count > 0
        ? F[folderCards.Count == 1 ? "FolderOne" : "FolderMany", folderCards.Count] + " · " + CountOf(scenes.Count)
        : query.Filtered || query.Search is not null
        ? T["CountOf", shown.Count, scenes.Count].Value
        : CountOf(shown.Count);

    protected override async Task OnInitializedAsync()
    {
        query = SceneFilters.Query(Navigation.Uri);
        if (!Access.CanView)
        {
            Navigation.NavigateTo("/organizations");
            return;
        }

        MakeDesk();
        if (!(await Plans.CurrentAsync()).Scenes)
        {
            locked = true;
            return;
        }

        now = Clock.GetUtcNow();
        zone = ScreenFormat.Zone((await Organizations.CurrentAsync())?.TimeZone);
        scenes = await Scenes.ListAsync();
        await LoadFoldersAsync();
        shown = desk.Scope(SceneFilters.Apply(scenes, query), s => s.Id, query.Search is not null || query.Filtered);
        await ReadFormAsync();
    }

    private async Task ReadFormAsync()
    {
        if ((OpenId ?? DeleteId) is { } id)
        {
            form = await Scenes.FindAsync(id) is { } scene ? SceneForm.Of(scene) : null;
            error = form is null ? T["Gone"].Value : null;
            if (form is not null && DeleteId is null)
            {
                form = form with
                {
                    Odd = await Shapes.OddAsync(form.Orientation, form.Layout, form.Parts, form.Fixed),
                    CanCompose = Access.CanEdit && await Shapes.CanComposeAsync(),
                };
            }
        }
        else if (New && Access.CanEdit)
        {
            form = new SceneForm(null, T["DefaultName", await Scenes.CountAsync() + 1], ScreenOrientation.Landscape, SceneRules.Default, [], 0);
        }

        if (form is null || DeleteId is not null)
        {
            return;
        }

        options = await Scenes.OptionsAsync(previews: true);
        await FolderLabels.ReadAsync();
        widgetsTab = Tab == "widgets" || Form("screen-tab") == "widgets";
        sceneWidgets = form.Id is { } sceneId ? await Widgets.OfSceneAsync(sceneId) : await Widgets.OfNewSceneAsync();
        var address = Form("Input.W.Rss.Address") ?? sceneWidgets.FirstOrDefault(w => w.Kind == WidgetKind.Rss)?.Settings.Address;
        if (!string.IsNullOrWhiteSpace(address))
        {
            widgetFeed = await Feeds.LatestAsync(address) is { } news ? new FeedCheck(FeedStatus.Found, news) : new FeedCheck(FeedStatus.Unreachable);
        }
    }

    private async Task SaveAsync()
    {
        if (form is null)
        {
            return;
        }

        var posted = WidgetForm.Posted(Http?.Request, sceneWidgets);
        var draft = new SceneDraft(Form("Input.Name"), Named<ScreenOrientation>("Input.Orientation") ?? form.Orientation, Named<SceneLayout>("Input.Layout") ?? form.Layout,
            [Part(1), Part(2), Part(3)])
        { Fixed = [Fixed(1), Fixed(2), Fixed(3)] };
        var result = await Scenes.SaveAsync(form.Id, uint.TryParse(Form("Input.Version"), out var version) ? version : 0, draft, posted);
        if (result.Outcome == ScreenOutcome.Done)
        {
            if (form.Id is null && result.Id is { } made)
            {
                await desk.KeepAsync([made]);
            }

            Navigation.NavigateTo(form.Id is null ? Here(folder?.Id, "done=Created") : result.Id is { } id && (await Scenes.FindAsync(id))?.Screens.Count > 0 ? "/scenes?done=SavedPending" : "/scenes?done=Saved");
            return;
        }

        (form, sceneWidgets) = (form with { Name = draft.Name ?? "", Orientation = draft.Orientation, Layout = draft.Layout, Parts = draft.Parts, Fixed = draft.Fixed }, posted ?? sceneWidgets);
        Explain(result);
    }

    /// <summary>« Dupliquer »: the copy opens in its window (rule 4 bis).</summary>
    private async Task DuplicateAsync()
    {
        if (form?.Id is not { } id)
        {
            return;
        }

        var copy = await Scenes.DuplicateAsync(id, name => T["CopyName", name].Value);
        if (copy is null)
        {
            (form, error) = (null, T["Gone"]);
            return;
        }

        await desk.FollowAsync(id, copy.Value);
        Navigation.NavigateTo(Link($"open={copy}&done=Duplicated"));
    }

    private async Task DeleteAsync()
    {
        if (form?.Id is not { } id)
        {
            return;
        }

        var result = await Scenes.DeleteAsync(id);
        if (result.Outcome == ScreenOutcome.Done)
        {
            Navigation.NavigateTo(Here(folder?.Id, "done=Deleted"));
            return;
        }

        if (result.Outcome == ScreenOutcome.InUse)
        {
            deleteRefused = T["DeleteRefused", form.Name, Users(result)];
            return;
        }

        (form, error) = (null, T["Gone"]);
    }

    private void Explain(SceneResult result)
    {
        switch (result.Outcome)
        {
            case ScreenOutcome.NameMissing:
                nameError = T["NameMissing"];
                break;
            case ScreenOutcome.NameTooLong:
                nameError = T["NameTooLong", Scene.NameMaxLength];
                break;
            case ScreenOutcome.LayoutRefused:
                dialogError = T["LayoutRefused"];
                break;
            case ScreenOutcome.PlanScenes:
                dialogError = T["PlanScenes"];
                break;
            case ScreenOutcome.PlaylistRefused:
                dialogError = T["PlaylistRefused"];
                break;
            case ScreenOutcome.SceneLoop:
                dialogError = T["SceneLoop", Users(result)];
                break;
            case ScreenOutcome.SceneFormat:
                dialogError = T["FormatInUse", Users(result)];
                break;
            case var widget when WidgetRefusal(widget) is { } refusal:
                (dialogError, widgetsTab) = (refusal, true);
                break;
            default:
                (form, error) = (null, result.Outcome == ScreenOutcome.Changed ? T["Changed"] : T["Gone"]);
                break;
        }
    }

    /// <summary>« Accueil, Hall 1 et 2 programmations ».</summary>
    private string Users(SceneResult result)
    {
        var names = result.Users.ToList();
        if (result.Schedules > 0)
        {
            names.Add(result.Schedules == 1 ? T["UseSchedulesOne"] : T["UseSchedulesMany", result.Schedules]);
        }

        return string.Join(", ", names);
    }

    private string? WidgetRefusal(ScreenOutcome outcome) => outcome switch
    {
        ScreenOutcome.WidgetTextMissing => S["WidgetTextMissing"].Value,
        ScreenOutcome.WidgetPlaceMissing => S["WidgetPlaceMissing"].Value,
        ScreenOutcome.WidgetLinkInvalid => S["WidgetLinkInvalid"].Value,
        ScreenOutcome.WidgetDateMissing => S["WidgetDateMissing"].Value,
        ScreenOutcome.WidgetTextTooLong => S["WidgetTextTooLong"].Value,
        ScreenOutcome.WidgetLabelTooLong => S["WidgetLabelTooLong", WidgetSettings.LabelMaxLength].Value,
        ScreenOutcome.WidgetPlaceTaken => S["WidgetPlaceTaken"].Value,
        ScreenOutcome.WidgetNoRoom => S["WidgetNoRoom"].Value,
        ScreenOutcome.WidgetRefused => S["WidgetRefused"].Value,
        ScreenOutcome.WidgetAddressInvalid => S["WidgetAddressInvalid"].Value,
        ScreenOutcome.WidgetNotAFeed => S["WidgetNotAFeed"].Value,
        ScreenOutcome.WidgetCountInvalid => S["WidgetCountInvalid", WidgetSettings.MaxTitles].Value,
        _ => null,
    };

    private Guid? Part(int number) => Guid.TryParse(Form($"Input.Part{number}"), out var id) ? id : null;

    /// <summary>A part posted « media:{id} » or « composition:{id} » shows that media or composition all the time (rule 7 bis).</summary>
    private Guid? Fixed(int number) =>
        Form($"Input.Part{number}") is { } posted
        && new[] { SceneRules.MediaPrefix, SceneRules.CompositionPrefix }.FirstOrDefault(p => posted.StartsWith(p, StringComparison.Ordinal)) is { } prefix
        && Guid.TryParse(posted[prefix.Length..], out var id) ? id : null;

    private T? Named<T>(string key) where T : struct, Enum =>
        Enum.TryParse<T>(Form(key), out var value) && Enum.IsDefined(value) && !int.TryParse(Form(key), out _) ? value : null;

    private string? Form(string key) => Http?.Request.HasFormContentType == true && Http.Request.Form.TryGetValue(key, out var value) ? value.ToString() : null;
}
