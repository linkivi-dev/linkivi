using Linkivi.Organizations.Contracts;
using Linkivi.Screens.Schedules;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;

namespace Linkivi.Screens.Pages;

/// <summary>The Programmation page: what it shows, and its forms (ecrans.md, rules 33 to 36 and 40).</summary>
public partial class SchedulesPage
{
    [CascadingParameter]
    private HttpContext? Http { get; set; }

    [SupplyParameterFromQuery(Name = "screen")]
    private Guid? ScreenId { get; set; }

    [SupplyParameterFromQuery(Name = "new")]
    private bool New { get; set; }

    [SupplyParameterFromQuery(Name = "playlist")]
    private Guid? Playlist { get; set; }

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
        board.Screens.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).Select(s => new ScreenOption(s.Id, s.Name)).ToList();

    protected override async Task OnInitializedAsync()
    {
        if (!Access.CanView)
        {
            Navigation.NavigateTo("/organizations");
            return;
        }

        board = await Schedules.ListAsync();
        shown = board.Screens.FirstOrDefault(s => s.Id == ScreenId) ?? board.Screens.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).FirstOrDefault();
        if (Access.CanEdit)
        {
            if (New)
            {
                editing = new ScheduleForm { Playlist = (Playlist ?? (board.Snapshot.Playlists.Count > 0 ? board.Snapshot.Playlists[0].Id : (Guid?)null))?.ToString() };
                if (Zones.Count == 1)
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
    private List<WeekGrid.Item> Items(Screen screen)
    {
        var zone = board.Snapshot.ZoneOf(screen);
        return board.Schedules.Where(v => !v.Schedule.Paused && !v.Ended && v.Schedule.Covers(screen.Id, zone))
            .Select(v => new WeekGrid.Item(v.Schedule.Slot, ScheduleText.Color(v.Color), v.Playlist)).ToList();
    }

    private string Legend(Screen screen) =>
        board.Snapshot.PlaylistOf(screen.PlaylistId)?.Name is { } own
            ? T["RestOfTheTime", System.Net.WebUtility.HtmlEncode(own)]
            : T["RestOfTheTimeNeutral"];

    /// <summary>The screen the window draws: the first one the schedule aims at, else the one of the page.</summary>
    private Screen? PreviewScreen()
    {
        if (editing?.Input() is { } input)
        {
            var aimed = board.Screens.FirstOrDefault(s => input.Target switch
            {
                ScheduleTarget.All => true,
                ScheduleTarget.Zones => input.Targets.Contains(board.Snapshot.ZoneOf(s)),
                _ => input.Targets.Contains(s.Id),
            });
            return aimed ?? shown;
        }

        return shown;
    }

    /// <summary>The schedule said in plain words, for one being changed (rule 35).</summary>
    private string? Summary() =>
        Edit is { } id && board.Schedules.FirstOrDefault(v => v.Schedule.Id == id) is { } view
            ? $"{ScheduleText.When(view.Schedule, T)} · {(view.Schedule.Target == ScheduleTarget.All ? T["AllScreens"] : string.Join(", ", view.Screens))}"
            : null;
}
