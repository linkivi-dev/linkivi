using Linkivi.Playlists.Contracts;
using Microsoft.AspNetCore.Components;

namespace Linkivi.Screens.Pages;

/// <summary>The scheduled publications on the Screens page (spec ecrans.md, rules 20 to 26).</summary>
public sealed partial class ScreensPage
{
    private IReadOnlyList<ScheduledPublicationView> planned = [];
    private SchedulePlan? plan;
    private ScheduledPublicationView? moving;
    private string? scheduleError;

    /// <summary>The Canva designs still in preparation that « Publier » warns of (rule 20).</summary>
    private IReadOnlyList<PreparingContent>? preparing;

    /// <summary>« new » opens the window for the waiting screens; a publication's id opens it to move that one.</summary>
    [SupplyParameterFromQuery(Name = "schedule")]
    private string? Schedule { get; set; }

    [SupplyParameterFromQuery(Name = "publication")]
    private Guid? DonePublication { get; set; }

    /// <summary>Waiting screens « Publier » left for a scheduled publication (rule 25).</summary>
    [SupplyParameterFromQuery(Name = "skipped")]
    private int? Skipped { get; set; }

    private bool ScheduleOpen => Schedule is not null;

    /// <summary>Tomorrow at 08:00 for a new publication; the planned moment when moving one.</summary>
    private string ScheduleDay => ScheduleMoment.Day(moving?.At ?? Tomorrow, zone);

    private string ScheduleTime => moving is { } publication ? ScheduleMoment.Time(publication.At, zone) : "08:00";

    private DateTimeOffset Tomorrow => TimeZoneInfo.ConvertTime(now, zone).AddDays(1);

    private string SkippedText => Skipped is > 0 and var skipped ? " " + (skipped == 1 ? T["SkippedOne"] : T["SkippedMany", skipped]) : "";

    /// <summary>« Rallumer jusqu'à … » (ecrans.md, rule 46): at once, without « Publier ».</summary>
    private async Task WakeAsync()
    {
        if (selected is null)
        {
            return;
        }

        var woken = await Remote.WakeAsync(Linkivi.Screens.Remote.RemoteTarget.Screen(selected.Id));
        if (woken.Outcome == ScreenOutcome.Done)
        {
            Navigation.NavigateTo($"/screens?done=Woken&screen={selected.Id}");
            return;
        }

        Explain(woken.Outcome);
    }

    private async Task ReadScheduleAsync()
    {
        planned = (await Scheduling.ListAsync()).Where(p => p.State == PublicationState.Planned).ToList();
        if (Schedule is null || !Access.CanEdit)
        {
            return;
        }

        if (Guid.TryParse(Schedule, out var id))
        {
            moving = planned.FirstOrDefault(p => p.Id == id && p.CanManage);
            error = moving is null ? T["ScheduleGone"].Value : null;
            return;
        }

        plan = await Scheduling.PlanAsync();
        if (plan.Screens.Count == 0)
        {
            error = T["NothingToPublish"].Value;
        }
        else if (plan.Outside is { } outside)
        {
            scheduleError = T["OutOfScope", outside];
        }
    }

    private string? ScheduleDone()
    {
        var publication = planned.FirstOrDefault(p => p.Id == DonePublication);
        return Done switch
        {
            "Scheduled" when publication is not null => publication.Screens.Count == 1
                ? T["DoneScheduledOne", ScheduleMoment.Long(publication.At, zone, T)].Value
                : T["DoneScheduledMany", ScheduleMoment.Long(publication.At, zone, T), publication.Screens.Count].Value,
            "Moved" when publication is not null => T["DoneMoved", ScheduleMoment.Long(publication.At, zone, T)].Value,
            "Cancelled" => T["DoneCancelled"].Value,
            _ => null,
        };
    }

    private async Task ScheduleAsync()
    {
        var at = ScheduleMoment.Parse(Form("Input.Day"), Form("Input.Time"), zone);
        if (moving is { } publication)
        {
            var outcome = await Scheduling.MoveAsync(publication.Id, at);
            if (outcome == ScreenOutcome.Done)
            {
                Navigation.NavigateTo($"/screens?done=Moved&publication={publication.Id}");
                return;
            }

            ExplainSchedule(outcome);
            return;
        }

        var (scheduled, created) = await Scheduling.ScheduleAsync(at);
        if (scheduled == ScreenOutcome.Done && created is not null)
        {
            Navigation.NavigateTo($"/screens?done=Scheduled&publication={created.Id}");
            return;
        }

        ExplainSchedule(scheduled);
    }

    private void ExplainSchedule(ScreenOutcome outcome) => scheduleError = outcome switch
    {
        ScreenOutcome.MomentMissing => T["MomentMissing"],
        ScreenOutcome.TooSoon => T["TooSoon"],
        ScreenOutcome.TooLate => T["TooLate"],
        ScreenOutcome.OutOfScope => T["OutOfScope", plan?.Outside ?? ""],
        ScreenOutcome.NothingToPublish => T["NothingToPublish"],
        ScreenOutcome.NotFound => T["ScheduleGone"],
        _ => T["Changed"],
    };

    private async Task PublishScheduledAsync(Guid id)
    {
        if (planned.FirstOrDefault(p => p.Id == id) is not { CanManage: true })
        {
            error = T["ScheduleGone"];
            return;
        }

        await AfterPublishAsync(await Publishing.PublishScheduledAsync(id, due: null));
    }

    private async Task CancelScheduleAsync(Guid id)
    {
        var outcome = await Scheduling.CancelAsync(id);
        if (outcome == ScreenOutcome.Done)
        {
            Navigation.NavigateTo("/screens?done=Cancelled");
            return;
        }

        error = outcome == ScreenOutcome.NotFound ? T["ScheduleGone"] : T["Changed"];
    }

    private async Task AfterPublishAsync(PublishResult result)
    {
        if (result.Outcome == ScreenOutcome.Done)
        {
            Navigation.NavigateTo($"/screens?done=Published&count={result.Published}" + (result.Skipped > 0 ? $"&skipped={result.Skipped}" : ""));
            return;
        }

        error = result.Outcome switch
        {
            ScreenOutcome.OutOfScope => T["OutOfScope", result.Outside ?? ""],
            ScreenOutcome.NothingToPublish when result.Skipped > 0 => T["AllHeld"],
            ScreenOutcome.NothingToPublish => T["NothingToPublish"],
            ScreenOutcome.NotAllowed => T["NotAllowed"],
            ScreenOutcome.NotFound => T["ScheduleGone"],
            _ => T["Changed"],
        };
        listing = await Screens.ListAsync();
        shown = WithEmptyZones(ScreenFilters.Apply(listing, query));
        await ReadScheduleAsync();
    }
}
