using Linkivi.Screens.Pages;
using Linkivi.Screens.Schedules;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>What the lighter « Programmer » window posts (ecrans.md, rule 35 bis): switches, the seven days, and back.</summary>
public class ScheduleFormTests
{
    private static ScheduleInput Read(params (string Key, string[] Values)[] fields) =>
        ScheduleForm.Read(new FormCollection(fields.ToDictionary(f => f.Key, f => new StringValues(f.Values)))).Input();

    [Fact]
    public void Switches_on_mean_all_day_and_no_end()
    {
        var input = Read(("kind", ["sleep"]), ("target", ["all"]), ("hours-mode", ["all"]), ("period-mode", ["none"]),
            ("days-mode", ["some"]), ("day", ["0", "1", "2", "3", "4", "5", "6"]));

        Assert.Equal((AgendaSlot.AllDays, 0, AgendaSlot.DayMinutes), (input.Days, input.Start, input.End));
        Assert.Equal((null, null), (input.From, input.To));
        Assert.Equal(ScheduleOutcome.Done, ScheduleRules.Check(input));
    }

    [Fact]
    public void Switches_off_take_the_hours_and_the_dates()
    {
        var input = Read(("kind", ["sleep"]), ("target", ["all"]), ("days-mode", ["some"]), ("day", ["0", "4"]),
            ("start", ["23:00"]), ("end", ["07:00"]), ("from", ["2026-12-14"]), ("to", ["2027-01-31"]));

        Assert.Equal((0b1_0001, 23 * 60, 7 * 60), (input.Days, input.Start, input.End));
        Assert.Equal((new DateOnly(2026, 12, 14), new DateOnly(2027, 1, 31)), (input.From, input.To));
    }

    [Fact]
    public void No_day_ticked_is_refused()
    {
        var input = Read(("kind", ["sleep"]), ("target", ["all"]), ("hours-mode", ["all"]), ("period-mode", ["none"]), ("days-mode", ["some"]));

        Assert.NotEqual(ScheduleOutcome.Done, ScheduleRules.Check(input));
    }

    [Fact]
    public void A_preset_sets_its_hours_and_keeps_no_end()
    {
        var form = ScheduleForm.FromPreset("nights")!;

        Assert.Equal((ScheduleForm.Some, ScheduleForm.NoEnd), (form.HoursMode, form.PeriodMode));
    }
}
