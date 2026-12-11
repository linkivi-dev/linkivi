using Linkivi.Screens.Scenes;
using Linkivi.Organizations.Contracts;
using Linkivi.Screens.Schedules;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;

namespace Linkivi.Screens.Pages;

/// <summary>The Programmation page: what it shows, and its forms (ecrans.md, rules 33 to 36 and 40).</summary>
public partial class SchedulesPage
{
    private IReadOnlyList<SceneChoice> scenes = [];

    [CascadingParameter]
    private HttpContext? Http { get; set; }

    [SupplyParameterFromQuery(Name = "screen")]
    private Guid? ScreenId { get; set; }

    [SupplyParameterFromQuery(Name = "new")]
    private bool New { get; set; }

    [SupplyParameterFromQuery(Name = "playlist")]
    private Guid? Playlist { get; set; }

    [SupplyParameterFromQuery(Name = "kind")]
    private string? Kind { get; set; }

    [SupplyParameterFromQuery(Name = "preset")]
    private string? Preset { get; set; }

    [SupplyParameterFromQuery(Name = "edit")]
    private Guid? Edit { get; set; }

    [SupplyParameterFromQuery(Name = "delete")]
    private Guid? Delete { get; set; }

    [SupplyParameterFromQuery(Name = "done")]
    private string? Done { get; set; }

    [SupplyParameterFromQuery(Name = "with")]
    private string? With { get; set; }

    private ScheduleBoard board = new([], [], new([], [], DateTimeOffset.UtcNow));
    private Screen? shown;
    private ScheduleForm? editing;
    private ScheduleView? deleting;
    private string? formError;
    private string? actError;

    private string BackPath => shown is null ? ScheduleList.Path : $"{ScheduleList.Path}?screen={shown.Id}";

    private DateOnly WeekStart => board.Snapshot.Today.AddDays(-Agenda.DayIndex(board.Snapshot.Today));

    private List<ZoneSummary> Zones => board.Snapshot.Zones.Where(z => Access.Sees(z.Id)).ToList();

    private IReadOnlyList<ScreenOption> ScreenOptions =>
        board.Screens.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(s => new ScreenOption(s.Id, s.Name, board.Snapshot.Zones.FirstOrDefault(z => z.Id == board.Snapshot.ZoneOf(s))?.Name)).ToList();

    protected override async Task OnInitializedAsync()
    {
        if (!Access.CanView)
        {
            Navigation.NavigateTo("/organizations");
            return;
        }

        await FolderLabels.ReadAsync();

        board = await Schedules.ListAsync();
        scenes = await SceneChoices.ChoicesAsync();
        shown = board.Screens.FirstOrDefault(s => s.Id == ScreenId) ?? board.Screens.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).FirstOrDefault();
        if (Access.CanEdit)
        {
            if (New)
            {
                editing = ScheduleForm.FromPreset(Preset) ?? new ScheduleForm { Kind = Kind == ScheduleForm.Sleep ? ScheduleForm.Sleep : "list" };
                editing.Playlist = (Playlist ?? (board.Snapshot.Playlists.Count > 0 ? board.Snapshot.Playlists[0].Id : (Guid?)null))?.ToString();
                if (editing.Kind == ScheduleForm.Sleep && Access.CanManage)
                {
                    editing.Target = ScheduleForm.All;
                }
                else if (Zones.Count == 1)
                {
                    editing.Zones.Add(Zones[0].Id);
                }
            }
            else if (board.Schedules.FirstOrDefault(v => v.Schedule.Id == Edit && v.CanChange) is { } view)
            {
                editing = ScheduleForm.Of(view.Schedule);
            }
        }

        deleting = board.Schedules.FirstOrDefault(v => v.Schedule.Id == Delete && v.CanChange);
    }

    private async Task SaveAsync()
    {
        if (Http?.Request.HasFormContentType != true || !Access.CanEdit)
        {
            return;
        }

        editing = ScheduleForm.Read(Http.Request.Form);
        var (outcome, _, overlaps) = await Schedules.SaveAsync(Edit, editing.Input());
        if (outcome != ScheduleOutcome.Done)
        {
            formError = T[$"Schedule{outcome}"];
            return;
        }

        if (Edit is null && editing.Preset == "evenings")
        {
            await Schedules.SaveAsync(null, editing.Weekend().Input());
        }

        var with = overlaps is null ? "" : $"&with={Uri.EscapeDataString(overlaps)}";
        Navigation.NavigateTo($"{BackPath}{(shown is null ? "?" : "&")}done=saved{with}");
    }

    private async Task ActAsync()
    {
        if (Http?.Request.HasFormContentType != true || Http.Request.Form["act"].ToString().Split(':') is not [var act, var id] || !Guid.TryParse(id, out var schedule))
        {
            return;
        }

        var outcome = act switch
        {
            "pause" => await Schedules.PauseAsync(schedule, true),
            "resume" => await Schedules.PauseAsync(schedule, false),
            "up" or "down" => await Schedules.MoveAsync(schedule, act == "up"),
            _ => ScheduleOutcome.NotFound,
        };
        if (outcome == ScheduleOutcome.Done)
        {
            Navigation.NavigateTo($"{BackPath}{(shown is null ? "?" : "&")}done={act}");
        }
        else
        {
            actError = T[$"Schedule{outcome}"];
        }
    }

    private async Task DeleteAsync()
    {
        if (deleting is not null && await Schedules.DeleteAsync(deleting.Schedule.Id) == ScheduleOutcome.Done)
        {
            Navigation.NavigateTo($"{BackPath}{(shown is null ? "?" : "&")}done=deleted");
        }
    }

    private string? DoneText() => Done switch
    {
        "saved" when With is { Length: > 0 } with => $"{T["DoneScheduleSaved"]} {T["DoneScheduleOverlap", with]}",
        "saved" => T["DoneScheduleSaved"],
        "pause" => T["DoneSchedulePaused"],
        "resume" => T["DoneScheduleResumed"],
        "up" or "down" => T["DoneScheduleMoved"],
        "deleted" => T["DoneScheduleDeleted"],
        _ => null,
    };

    /// <summary>The schedules that aim at this screen, by priority, as the week draws them.</summary>
    /// <summary>In the window, the schedule being changed is the one in focus (rule 35 bis).</summary>
    private List<WeekGrid.Item> Items(Screen screen)
    {
        var zone = board.Snapshot.ZoneOf(screen);
        return board.Schedules.Where(v => !v.Schedule.Paused && !v.Ended && v.Schedule.Covers(screen.Id, zone))
            .Select(v => new WeekGrid.Item(v.Schedule.Slot, ScheduleText.Color(v.Color), v.Playlist, v.Schedule.Kind == ScheduleKind.Sleep, editing is not null && v.Schedule.Id == Edit))
            .ToList();
    }

    private string Legend(Screen screen) =>
        board.Snapshot.PlaylistOf(screen.PlaylistId)?.Name is { } own
            ? T["RestOfTheTime", System.Net.WebUtility.HtmlEncode(own)]
            : T["RestOfTheTimeNeutral"];

    /// <summary>The weeks the window can draw: of the first 12 screens the schedule aims at, else of the page's screen (rule 35 bis).</summary>
    private List<SchedulePreview.Week> PreviewScreens()
    {
        var aimed = editing?.Input() is { } input
            ? Aimed(input).OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).Take(PreviewLimit).ToList()
            : [];
        var screens = aimed.Count > 0 ? aimed : shown is null ? [] : [shown];
        return screens.Select(s => new SchedulePreview.Week(s.Id, s.Name, Items(s), board.Snapshot.PlaylistOf(s.PlaylistId)?.Name)).ToList();
    }

    private const int PreviewLimit = 12;

    private IEnumerable<Screen> Aimed(ScheduleInput input) => board.Screens.Where(s => input.Target switch
    {
        ScheduleTarget.All => true,
        ScheduleTarget.Zones => input.Targets.Contains(board.Snapshot.ZoneOf(s)),
        _ => input.Targets.Contains(s.Id),
    });

    /// <summary>« Veille 100 h 30 par semaine sur 6 écrans », weekend of « Soirs et week-end » included (rule 42).</summary>
    private string? SleepSummary()
    {
        if (editing is not { Kind: ScheduleForm.Sleep } || editing.Input() is not { Start: >= 0, End: >= 0 } input)
        {
            return null;
        }

        List<AgendaSlot> slots = [new(null, input.Days, input.Start, input.End, null, null)];
        if (Edit is null && editing.Preset == "evenings" && editing.Weekend().Input() is var weekend)
        {
            slots.Add(new(null, weekend.Days, weekend.Start, weekend.End, null, null));
        }

        var minutes = ScheduleRules.WeekMinutes(slots);
        var hours = minutes % 60 == 0 ? $"{minutes / 60} h" : $"{minutes / 60} h {minutes % 60:00}";
        var screens = Aimed(input).Count();
        return screens == 1 ? T["SleepSummaryOne", hours] : T["SleepSummaryMany", hours, screens];
    }

    /// <summary>The schedule said in plain words, for one being changed (rule 35).</summary>
    private string? Summary() =>
        Edit is { } id && board.Schedules.FirstOrDefault(v => v.Schedule.Id == id) is { } view
            ? $"{ScheduleText.When(view.Schedule, T)} · {(view.Schedule.Target == ScheduleTarget.All ? T["AllScreens"] : string.Join(", ", view.Screens))}"
            : null;
}
