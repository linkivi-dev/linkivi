using Linkivi.Feeds.Contracts;
using Linkivi.Screens.Pages.Widgets;
using Linkivi.Screens.Widgets;
using Microsoft.AspNetCore.Components;

namespace Linkivi.Screens.Pages;

/// <summary>The Widgets tab of the window of a screen and « Copier sur d'autres écrans » (ecrans.md, rule 49; applications.md, rule 29).</summary>
public sealed partial class ScreensPage
{
    private IReadOnlyList<ScreenWidget> screenWidgets = [];

    /// <summary>The latest articles of the Flux RSS widget's feed, for its preview and the line under its address (applications.md, rule 59).</summary>
    private FeedCheck? widgetFeed;
    private IReadOnlyList<CopyTarget>? copyTargets;
    private bool widgetsTab;

    /// <summary>« widgets » opens the window of a screen on its Widgets tab.</summary>
    [SupplyParameterFromQuery(Name = "tab")]
    private string? Tab { get; set; }

    /// <summary>The widget picked in the Widgets tab.</summary>
    [SupplyParameterFromQuery(Name = "w")]
    private string? Picked { get; set; }

    /// <summary>The widget to copy from the open screen to others.</summary>
    [SupplyParameterFromQuery(Name = "copy")]
    private string? Copy { get; set; }

    /// <summary>The screens a copy left aside, their place being taken there.</summary>
    [SupplyParameterFromQuery(Name = "left")]
    private string? Left { get; set; }

    private WidgetKind? CopyKind => Kind(Copy);

    private WidgetKind? SelectedWidget => Kind(Form("widget-selected")) ?? Kind(Picked) ?? CopyKind;

    private async Task ReadWidgetsAsync()
    {
        widgetsTab = Tab == "widgets" || Form("screen-tab") == "widgets";
        if (selected is null || OpenId is null)
        {
            return;
        }

        screenWidgets = await Widgets.OfScreenAsync(selected.Id);
        var address = Form("Input.W.Rss.Address") ?? screenWidgets.FirstOrDefault(w => w.Kind == WidgetKind.Rss)?.Settings.Address;
        if (!string.IsNullOrWhiteSpace(address))
        {
            widgetFeed = await Feeds.LatestAsync(address) is { } news ? new FeedCheck(FeedStatus.Found, news) : new FeedCheck(FeedStatus.Unreachable);
        }

        if (CopyKind is { } kind && Access.CanEdit && screenWidgets.Any(w => w.Kind == kind && w.On))
        {
            copyTargets = await Widgets.CopyTargetsAsync(selected.Id, kind);
        }
    }

    /// <summary>
    /// What the Widgets tab posted (rules 23 to 28): one widget per kind it showed; a missing choice keeps what the screen has. Null when the
    /// window showed no widget.
    /// </summary>
    private List<ScreenWidget>? PostedWidgets()
    {
        if (Http?.Request.HasFormContentType != true || Http.Request.Form["Input.W.Shown"] is not { Count: > 0 } shown)
        {
            return null;
        }

        var posted = new List<ScreenWidget>();
        foreach (var kind in shown.Select(Kind).OfType<WidgetKind>().Distinct())
        {
            var had = screenWidgets.FirstOrDefault(w => w.Kind == kind) ?? WidgetRules.Default(kind);
            string Value(string name) => Form($"Input.W.{kind}.{name}") ?? "";
            var settings = new WidgetSettings(
                Value("Face") is { Length: > 0 } face ? face : had.Settings.Face,
                Value("Date") is { Length: > 0 } date ? date : had.Settings.Date,
                Value("Hour24") is { Length: > 0 } hour ? hour == "true" : had.Settings.Hour24,
                Form($"Input.W.{kind}.Text") ?? had.Settings.Text,
                Form($"Input.W.{kind}.Label") ?? had.Settings.Label,
                Value("Speed") is { Length: > 0 } speed ? speed : had.Settings.Speed,
                Value("Align") is { Length: > 0 } align ? align : had.Settings.Align,
                Form($"Input.W.{kind}.Address") ?? had.Settings.Address,
                Value("Count") is { Length: > 0 } count ? int.TryParse(count, out var n) ? n : 0 : had.Settings.Count,
                Value("Separator") is { Length: > 0 } separator ? separator : had.Settings.Separator,
                Value("Time") is { Length: > 0 } time ? time == "true" : had.Settings.Time);
            posted.Add(new ScreenWidget(
                kind, Value("On") == "true", Named<WidgetPlace>($"Input.W.{kind}.Place") ?? had.Place, Named<WidgetSize>($"Input.W.{kind}.Size") ?? had.Size,
                Named<WidgetLook>($"Input.W.{kind}.Look") ?? had.Look, settings));
        }

        return posted;
    }

    /// <summary>After « Enregistrer », « Copier sur d'autres écrans » opens the choice of screens; otherwise the page says it is saved.</summary>
    private string AfterSave(Guid id, bool pending) =>
        Kind(Form("copy")) is { } copy ? $"/screens?open={id}&copy={copy}" : pending ? "/screens?done=SavedPending" : "/screens?done=Saved";

    private async Task CopyAsync()
    {
        if (selected is null || CopyKind is not { } kind)
        {
            return;
        }

        var targets = (Http?.Request.Form["Input.Targets"] ?? default).Select(v => Guid.TryParse(v, out var id) ? id : Guid.Empty).Where(id => id != Guid.Empty).ToList();
        var result = await Widgets.CopyAsync(selected.Id, kind, targets);
        Navigation.NavigateTo(result.Outcome == WidgetOutcome.Done
            ? $"/screens?done=Copied&count={result.Copied}&w={kind}&left={Uri.EscapeDataString(string.Join(", ", result.Skipped))}"
            : $"/screens?open={selected.Id}&tab=widgets&w={kind}");
    }

    private string CopiedText()
    {
        var name = Kind(Picked) is { } kind ? WidgetNames[kind] : "";
        var copied = Count == 1 ? T["DoneCopiedOne", name] : T["DoneCopiedMany", name, Count ?? 0];
        return string.IsNullOrEmpty(Left) ? copied : copied + " " + T["DoneCopiedLeft", Left];
    }

    /// <summary>A refused widget is explained in the window, on its Widgets tab.</summary>
    private string? WidgetRefusal(ScreenOutcome outcome) => outcome switch
    {
        ScreenOutcome.WidgetTextMissing => T["WidgetTextMissing"].Value,
        ScreenOutcome.WidgetTextTooLong => T["WidgetTextTooLong"].Value,
        ScreenOutcome.WidgetLabelTooLong => T["WidgetLabelTooLong", WidgetSettings.LabelMaxLength].Value,
        ScreenOutcome.WidgetPlaceTaken => T["WidgetPlaceTaken"].Value,
        ScreenOutcome.WidgetNoRoom => T["WidgetNoRoom"].Value,
        ScreenOutcome.WidgetRefused => T["WidgetRefused"].Value,
        ScreenOutcome.WidgetAddressInvalid => T["WidgetAddressInvalid"].Value,
        ScreenOutcome.WidgetNotAFeed => T["WidgetNotAFeed"].Value,
        ScreenOutcome.WidgetCountInvalid => T["WidgetCountInvalid", WidgetSettings.MaxTitles].Value,
        _ => null,
    };

    private Dictionary<WidgetKind, string> WidgetNames =>
        Enum.GetValues<WidgetKind>().ToDictionary(k => k, k => Widget[$"Widget{WidgetCatalogue.Of(k).Key}"].Value);

    private static WidgetKind? Kind(string? name) =>
        Enum.TryParse<WidgetKind>(name, ignoreCase: true, out var kind) && Enum.IsDefined(kind) && !int.TryParse(name, out _) ? kind : null;
}
