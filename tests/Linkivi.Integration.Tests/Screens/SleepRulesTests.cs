using Linkivi.Screens.Pages;
using Linkivi.Screens.Schedules;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>The rules of standby that need no database (ecrans.md, rules 41 to 46; ADR 0021).</summary>
public class SleepRulesTests
{
    private static readonly Guid Promo = Guid.NewGuid();

    /// <summary>Thursday 3 December 2026.</summary>
    private static DateTime At(int day, int hour, int minute = 0) => new(2026, 12, day, hour, minute, 0, DateTimeKind.Unspecified);

    [Fact]
    public void A_sleep_has_no_list_and_needs_none()
    {
        var input = new ScheduleInput(ScheduleKind.Sleep, null, ScheduleTarget.All, [], AgendaSlot.AllDays, 22 * 60, 6 * 60, null, null);

        Assert.Equal(ScheduleOutcome.Done, ScheduleRules.Check(input));
        Assert.True(new AgendaSlot(null, AgendaSlot.AllDays, 0, AgendaSlot.DayMinutes).IsSleep);
    }

    [Fact]
    public void A_list_placed_higher_wakes_the_screen_and_switching_back_on_skips_the_sleep_until_the_moment_given()
    {
        var night = new AgendaSlot(null, AgendaSlot.AllDays, 22 * 60, 6 * 60);
        var openDoors = new AgendaSlot(Promo, 1 << 3, 22 * 60, 23 * 60);

        Assert.True(Agenda.At([night], At(3, 23))!.IsSleep);
        Assert.Equal(Promo, Agenda.At([openDoors, night], At(3, 22, 30))!.Playlist);
        Assert.Null(Agenda.At([night], At(3, 23), awake: At(4, 1)));
        Assert.True(Agenda.At([night], At(4, 1), awake: At(4, 1))!.IsSleep);
    }

    [Fact]
    public void The_presets_fill_days_and_hours_and_evenings_brings_its_weekend()
    {
        var evenings = ScheduleForm.FromPreset("evenings")!;
        var nights = ScheduleForm.FromPreset("nights")!.Input();
        var weekend = ScheduleForm.FromPreset("weekend")!.Input();
        var input = evenings.Input();
        var saturday = evenings.Weekend().Input();

        Assert.Equal((0b001_1111, 20 * 60, (6 * 60) + 30), (input.Days, input.Start, input.End));
        Assert.Equal(ScheduleKind.Sleep, input.Kind);
        Assert.Equal((0b110_0000, 0, AgendaSlot.DayMinutes), (saturday.Days, saturday.Start, saturday.End));
        Assert.Equal((AgendaSlot.AllDays, 22 * 60, 6 * 60), (nights.Days, nights.Start, nights.End));
        Assert.Equal((0b110_0000, 0, AgendaSlot.DayMinutes), (weekend.Days, weekend.Start, weekend.End));
        Assert.Null(ScheduleForm.FromPreset("holidays"));
    }

    [Fact]
    public void The_hours_of_standby_count_each_minute_of_the_week_once()
    {
        AgendaSlot[] eveningsAndWeekend =
        [
            new(null, 0b001_1111, 20 * 60, (6 * 60) + 30),
            new(null, 0b110_0000, 0, AgendaSlot.DayMinutes),
        ];

        Assert.Equal(94 * 60, ScheduleRules.WeekMinutes(eveningsAndWeekend));
        Assert.Equal(56 * 60, ScheduleRules.WeekMinutes([new(null, AgendaSlot.AllDays, 22 * 60, 6 * 60)]));
    }
}
