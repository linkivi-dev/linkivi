using Microsoft.AspNetCore.Components;
using Linkivi.Screens.Widgets;
using Microsoft.AspNetCore.Http;

namespace Linkivi.Screens.Pages.Widgets;

/// <summary>Réglages > Widgets: the list, the window that adds a widget, the window of a widget, the switch and the deletion.</summary>
public sealed partial class WidgetsPage
{
    private const string Path = "/settings/widgets";

    private WidgetListing listing = new([], 0, false);
    private WidgetWindow? window;
    private WidgetForm? form;
    private WidgetRow? deleting;
    private string? error;
    private string? dialogError;
    private DateTime local;
    private string timeZone = "UTC";

    [CascadingParameter]
    private HttpContext? Http { get; set; }

    [SupplyParameterFromQuery(Name = "add")]
    private bool Add { get; set; }

    /// <summary>The rubric of the Store: « ready » or a rubric's title key.</summary>
    [SupplyParameterFromQuery(Name = "cat")]
    private string? Cat { get; set; }

    /// <summary>« clock », « ticker » or « message »: the window of a new widget.</summary>
    [SupplyParameterFromQuery(Name = "new")]
    private string? New { get; set; }

    [SupplyParameterFromQuery(Name = "open")]
    private Guid? Open { get; set; }

    [SupplyParameterFromQuery(Name = "delete")]
    private Guid? Delete { get; set; }

    [SupplyParameterFromQuery(Name = "done")]
    private string? Done { get; set; }

    [SupplyParameterFromQuery(Name = "name")]
    private string? DoneName { get; set; }

    private WidgetKind? Kind => window?.Widget?.Kind ?? (Enum.TryParse<WidgetKind>(New, ignoreCase: true, out var kind) && Enum.IsDefined(kind) ? kind : null);

    private string? DoneText => Done switch
    {
        "added" or "saved" or "on" or "off" or "deleted" when DoneName is { } name => T["Done_" + Done, name].Value,
        _ => null,
    };

    protected override async Task OnInitializedAsync()
    {
        if (!Access.CanView)
        {
            Navigation.NavigateTo("/organizations");
            return;
        }

        listing = await Widgets.ListAsync();
        timeZone = (await Organizations.CurrentAsync())?.TimeZone ?? "UTC";
        local = TimeZoneInfo.ConvertTime(Clock.GetUtcNow(), ScreenFormat.Zone(timeZone)).DateTime;
        if (!Access.CanManage)
        {
            return;
        }

        if (Open is { } id || Kind is not null)
        {
            window = await Widgets.WindowAsync(Open);
            if (window is null)
            {
                error = T["Gone"];
                return;
            }

            form = Posted() ?? Shown(window, Kind!.Value);
        }
        else if (Delete is { } doomed)
        {
            deleting = listing.Rows.FirstOrDefault(r => r.Id == doomed);
            error = deleting is null ? T["Gone"].Value : null;
        }
    }

    private async Task SaveAsync()
    {
        if (window is null || form is null || Kind is not { } kind)
        {
            return;
        }

        var (outcome, _) = await Widgets.SaveAsync(window.Widget?.Id, uint.TryParse(Field("Input.Version"), out var version) ? version : 0, form with { Kind = kind });
        if (outcome == WidgetOutcome.Done)
        {
            Navigation.NavigateTo($"{Path}?done={(window.Widget is null ? "added" : "saved")}&name={Uri.EscapeDataString(form.Name.Trim())}");
            return;
        }

        dialogError = T["Refused_" + outcome];
    }

    private async Task SwitchAsync()
    {
        var act = Field("act")?.Split(':');
        if (act is not [var state and ("on" or "off"), var text] || !Guid.TryParse(text, out var id) || listing.Rows.FirstOrDefault(r => r.Id == id) is not { } row)
        {
            error = T["Gone"];
            return;
        }

        var outcome = await Widgets.SwitchAsync(id, state == "on");
        if (outcome == WidgetOutcome.Done)
        {
            Navigation.NavigateTo($"{Path}?done={state}&name={Uri.EscapeDataString(row.Name)}");
            return;
        }

        error = T["Refused_" + outcome];
    }

    private async Task DeleteAsync()
    {
        if (deleting is null)
        {
            return;
        }

        var outcome = await Widgets.DeleteAsync(deleting.Id);
        if (outcome == WidgetOutcome.Done)
        {
            Navigation.NavigateTo($"{Path}?done=deleted&name={Uri.EscapeDataString(deleting.Name)}");
            return;
        }

        error = T["Gone"];
    }

    /// <summary>The widget's settings, or a new one's: its name, a corner (a band for a ticker), on every screen.</summary>
    private WidgetForm Shown(WidgetWindow shown, WidgetKind kind) => shown.Widget is { } widget
        ? new WidgetForm(widget.Kind, widget.Name, widget.Place, widget.Size, widget.Look, widget.AllScreens, widget.ZoneIds, widget.Settings)
        : new WidgetForm(
            kind, T["Widget" + WidgetCatalogue.Of(kind).Key], FreePlace(shown, kind), WidgetSize.Medium, WidgetLook.Dark, true, [], new WidgetSettings());

    /// <summary>The first place no other widget takes everywhere: bottom right for the clock, the bottom band for a ticker.</summary>
    private static WidgetPlace FreePlace(WidgetWindow shown, WidgetKind kind)
    {
        WidgetPlace[] order = kind == WidgetKind.Ticker
            ? [WidgetPlace.BandBottom, WidgetPlace.BandTop]
            : [WidgetPlace.BottomRight, WidgetPlace.TopRight, WidgetPlace.TopLeft, WidgetPlace.BottomLeft, WidgetPlace.BandBottom, WidgetPlace.BandTop];
        return order.FirstOrDefault(p => !shown.Takers.Any(t => WidgetChecks.Clash(new WidgetTaker("", p, true, []), t)), order[0]);
    }

    /// <summary>What the window posted, shown again when it is refused.</summary>
    private WidgetForm? Posted()
    {
        if (Http?.Request.HasFormContentType != true || Field("Input.Name") is not { } name)
        {
            return null;
        }

        var all = Field("Input.AllScreens") != "false";
        var zones = Http.Request.Form["Input.Zones"].Select(z => Guid.TryParse(z, out var zone) ? zone : Guid.Empty).Where(z => z != Guid.Empty).ToList();
        var settings = new WidgetSettings(
            Field("Input.Face") ?? "digital", Field("Input.Date") ?? "short", Field("Input.Hour24") != "false", Field("Input.Text") ?? "",
            Field("Input.Label") ?? "", Field("Input.Speed") ?? "normal");
        return new WidgetForm(
            Kind ?? WidgetKind.Clock, name, Parse(Field("Input.Place"), WidgetPlace.BottomRight), Parse(Field("Input.Size"), WidgetSize.Medium),
            Parse(Field("Input.Look"), WidgetLook.Dark), all, zones, settings);
    }

    private static T Parse<T>(string? text, T fallback)
        where T : struct, Enum =>
        Enum.TryParse<T>(text, out var value) && Enum.IsDefined(value) && !int.TryParse(text, out _) ? value : fallback;

    private string? Field(string key) => Http?.Request.HasFormContentType == true && Http.Request.Form.TryGetValue(key, out var value) ? value.ToString() : null;

    private string Summary(WidgetRow row) => row.Kind switch
    {
        WidgetKind.Clock => $"{T["WidgetClock"]} · {T["Face_" + row.Settings.Face]}" + (row.Settings.Date == "none" ? "" : $", {T["WithDate"]}"),
        _ => $"{T["Widget" + WidgetCatalogue.Of(row.Kind).Key]} · « {Cut(row.Settings.Text.Replace('\n', ' '))} »",
    };

    private string Where(WidgetRow row) =>
        row.AllScreens ? T["AllScreens"] : $"{string.Join(", ", row.Zones)} · {Count(row.Screens)}";

    private string Count(int screens) => screens == 1 ? T["ScreenOne"] : T["ScreenCount", screens];

    private static string Cut(string text) => text.Length <= 40 ? text : text[..39].TrimEnd() + "…";
}
