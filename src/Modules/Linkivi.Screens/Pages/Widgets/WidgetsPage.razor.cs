using Linkivi.Screens.Widgets;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;

namespace Linkivi.Screens.Pages.Widgets;

/// <summary>Réglages > Widgets: the switches, and the confirmation before a widget in use is turned off (applications.md, rule 22).</summary>
public sealed partial class WidgetsPage
{
    private const string Path = "/settings/widgets";

    private WidgetListing listing = new([], 0, false);

    [CascadingParameter]
    private HttpContext? Http { get; set; }

    /// <summary>The widget in use to turn off, after the confirmation.</summary>
    [SupplyParameterFromQuery(Name = "off")]
    private string? OffName { get; set; }

    [SupplyParameterFromQuery(Name = "done")]
    private string? Done { get; set; }

    [SupplyParameterFromQuery(Name = "kind")]
    private string? DoneKind { get; set; }

    [SupplyParameterFromQuery(Name = "refused")]
    private string? Refused { get; set; }

    [SupplyParameterFromQuery(Name = "scenes")]
    private string? Scenes { get; set; }

    private WidgetKind? Off => Parse(OffName);

    private string? DoneText => Done is "on" or "off" or "offUsed" && Parse(DoneKind) is { } kind
        ? T["Done_" + Done, T["Widget" + WidgetCatalogue.Of(kind).Key]].Value
        : null;

    protected override async Task OnInitializedAsync()
    {
        if (!Access.CanView)
        {
            Navigation.NavigateTo("/organizations");
            return;
        }

        listing = await Widgets.ListAsync();
    }

    /// <summary>A widget in use asks first before it is turned off (rule 22); otherwise the switch acts at once.</summary>
    private async Task SwitchAsync()
    {
        if (!Access.CanManage || Form("act")?.Split(':') is not [var name, var state] || state is not ("on" or "off") || Parse(name) is not { } kind)
        {
            return;
        }

        if (state == "off" && listing.Rows.FirstOrDefault(r => r.Kind == kind) is { Screens.Count: > 0 })
        {
            Navigation.NavigateTo($"{Path}?off={kind}");
            return;
        }

        Navigation.NavigateTo(After(await Widgets.SwitchAsync(kind, state == "on"), state, kind));
    }

    private async Task TurnOffAsync()
    {
        if (Access.CanManage && Parse(Form("kind")) is { } kind)
        {
            Navigation.NavigateTo(After(await Widgets.SwitchAsync(kind, false), "offUsed", kind));
        }
    }

    /// <summary>The page says it is done, or names the scenes that refuse it (scenes.md, rule 17).</summary>
    private static string After(IReadOnlyList<string> scenes, string state, WidgetKind kind) =>
        scenes.Count > 0 ? $"{Path}?refused={kind}&scenes={Uri.EscapeDataString(string.Join(", ", scenes))}" : $"{Path}?done={state}&kind={kind}";

    /// <summary>The last widget may not be turned off while scenes carry widgets and nothing else shows them.</summary>
    private string? RefusedText => Parse(Refused) is { } kind && !string.IsNullOrEmpty(Scenes)
        ? T["OffRefusedScenes", T["Widget" + WidgetCatalogue.Of(kind).Key], Scenes].Value
        : null;

    private string Use(WidgetRow row) =>
        row.Screens.Count == 0 ? T["UsedNone"] : T[row.Screens.Count == 1 ? "UsedOne" : "UsedMany", row.Screens.Count, listing.ScreenCount];

    private string Names(IReadOnlyList<string> names) =>
        names.Count == 1 ? names[0] : T["NamesAnd", string.Join(", ", names.Take(names.Count - 1)), names[^1]];

    private string? Form(string key) => Http?.Request.HasFormContentType == true && Http.Request.Form.TryGetValue(key, out var value) ? value.ToString() : null;

    private static WidgetKind? Parse(string? name) =>
        Enum.TryParse<WidgetKind>(name, ignoreCase: true, out var kind) && Enum.IsDefined(kind) && !int.TryParse(name, out _) ? kind : null;
}
