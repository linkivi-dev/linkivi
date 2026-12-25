using Linkivi.Screens;
using Linkivi.Screens.Schedules;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>The rules of list scheduling that need no database (ecrans.md, rules 31 to 39; ADR 0020).</summary>
public class ListScheduleRulesTests
{
    private const int Weekdays = 0b001_1111;
    private static readonly Guid Promo = Guid.NewGuid();
    private static readonly Guid Night = Guid.NewGuid();

    /// <summary>Thursday 3 December 2026.</summary>
    private static DateTime At(int day, int hour, int minute = 0) => new(2026, 12, day, hour, minute, 0, DateTimeKind.Unspecified);

    [Theory]
    [InlineData(3, 11, 59, false)]
    [InlineData(3, 12, 0, true)]
    [InlineData(3, 13, 59, true)]
    [InlineData(3, 14, 0, false)]
    [InlineData(5, 12, 30, false)]
    public void A_slot_applies_on_its_days_from_its_start_until_its_end(int day, int hour, int minute, bool applies) =>
        Assert.Equal(applies, new AgendaSlot(Promo, Weekdays, 12 * 60, 14 * 60).AppliesAt(At(day, hour, minute)));

    [Fact]
    public void A_slot_that_passes_midnight_belongs_to_the_day_it_starts()
    {
        var friday = new AgendaSlot(Night, 1 << 4, 22 * 60, 6 * 60);

        Assert.True(friday.AppliesAt(At(4, 23)));
        Assert.True(friday.AppliesAt(At(5, 5, 59)));
        Assert.False(friday.AppliesAt(At(5, 6)));
        Assert.False(friday.AppliesAt(At(5, 23)));
        Assert.False(friday.AppliesAt(At(4, 5)));
    }

    [Fact]
    public void A_period_counts_on_the_day_the_slot_starts_and_ends_after_its_last_day()
    {
        var slot = new AgendaSlot(Night, AgendaSlot.AllDays, 22 * 60, 2 * 60, new DateOnly(2026, 12, 3), new DateOnly(2026, 12, 4));

        Assert.False(slot.AppliesAt(At(3, 1)));
        Assert.True(slot.AppliesAt(At(3, 22)));
        Assert.True(slot.AppliesAt(At(5, 1)));
        Assert.False(slot.AppliesAt(At(5, 22)));
        Assert.False(slot.EndedBefore(new DateOnly(2026, 12, 4)));
        Assert.True(slot.EndedBefore(new DateOnly(2026, 12, 5)));
    }

    [Fact]
    public void The_first_slot_that_applies_wins_and_the_rest_of_the_time_is_the_screens_own_list()
    {
        var promo = new AgendaSlot(Promo, AgendaSlot.AllDays, 12 * 60, 14 * 60);
        var allDay = new AgendaSlot(Night, Weekdays, 0, AgendaSlot.DayMinutes);
        IReadOnlyList<AgendaSlot> agenda = [promo, allDay];

        Assert.Equal(promo, Agenda.At(agenda, At(3, 12, 30)));
        Assert.Equal(allDay, Agenda.At(agenda, At(3, 9)));
        Assert.Null(Agenda.At(agenda, At(5, 9)));
        Assert.Equal(
            [(At(3, 11), allDay), (At(3, 12), promo), (At(3, 14), allDay)],
            Agenda.Changes(agenda, At(3, 11), 6 * 60));
    }

    [Fact]
    public void The_next_wake_is_the_end_of_the_standby_under_way_or_of_the_next_one()
    {
        var night = new AgendaSlot(null, AgendaSlot.AllDays, 22 * 60, 6 * 60);
        var weekend = new AgendaSlot(null, 0b110_0000, 0, AgendaSlot.DayMinutes);
        var message = new AgendaSlot(Promo, AgendaSlot.AllDays, 23 * 60, (23 * 60) + 30);

        Assert.Equal(At(4, 6), Agenda.NextWake([night], At(3, 23, 15)));
        Assert.Equal(At(4, 6), Agenda.NextWake([night], At(4, 5, 59)));
        Assert.Equal(At(4, 6), Agenda.NextWake([night], At(3, 13)));
        Assert.Equal(At(7, 6), Agenda.NextWake([night, weekend], At(5, 9)));
        Assert.Equal(At(3, 23), Agenda.NextWake([message, night], At(3, 22, 30)));
        Assert.Null(Agenda.NextWake([message], At(3, 13)));
        Assert.Null(Agenda.NextWake([new(null, AgendaSlot.AllDays, 0, AgendaSlot.DayMinutes)], At(3, 13)));
    }

    [Fact]
    public void An_agenda_is_written_as_JSON_and_a_finished_slot_no_longer_counts()
    {
        var ended = new AgendaSlot(Promo, AgendaSlot.AllDays, 0, AgendaSlot.DayMinutes, null, new DateOnly(2026, 12, 2));
        var running = new AgendaSlot(Night, Weekdays, 22 * 60, 6 * 60);
        var text = Agenda.Write([ended, running]);

        Assert.Equal([ended, running], Agenda.Read(text));
        Assert.Equal(Agenda.Write([running]), Agenda.Live(text, new DateOnly(2026, 12, 3)));
        Assert.Equal("", Agenda.Write([]));
        Assert.Empty(Agenda.Read(""));
    }

    [Theory]
    [InlineData(true, ScheduleTarget.Screens, 1, AgendaSlot.AllDays, 0, 1440, "Done")]
    [InlineData(true, ScheduleTarget.All, 0, AgendaSlot.AllDays, 1320, 360, "Done")]
    [InlineData(false, ScheduleTarget.All, 0, AgendaSlot.AllDays, 0, 1440, "PlaylistMissing")]
    [InlineData(true, ScheduleTarget.Zones, 0, AgendaSlot.AllDays, 0, 1440, "TargetsMissing")]
    [InlineData(true, ScheduleTarget.All, 0, 0, 0, 1440, "DaysMissing")]
    [InlineData(true, ScheduleTarget.All, 0, AgendaSlot.AllDays, 600, 600, "HoursInvalid")]
    [InlineData(true, ScheduleTarget.All, 0, AgendaSlot.AllDays, 600, 1500, "HoursInvalid")]
    public void Programmer_asks_for_a_list_targets_days_and_distinct_hours(
        bool playlist, ScheduleTarget target, int targets, int days, int start, int end, string outcome) =>
        Assert.Equal(Enum.Parse<ScheduleOutcome>(outcome), ScheduleRules.Check(new ScheduleInput(ScheduleKind.List,
            playlist ? Promo : null, target, Enumerable.Range(0, targets).Select(_ => Guid.NewGuid()).ToList(), days, start, end, null, null)));

    [Fact]
    public void A_period_that_ends_before_it_starts_is_refused() =>
        Assert.Equal(ScheduleOutcome.PeriodInvalid, ScheduleRules.Check(new ScheduleInput(ScheduleKind.List,
            Promo, ScheduleTarget.All, [], AgendaSlot.AllDays, 0, AgendaSlot.DayMinutes, new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 9))));

    [Fact]
    public void Two_slots_overlap_only_when_they_share_a_moment_of_the_week_and_their_periods_meet()
    {
        var lunch = new AgendaSlot(Promo, Weekdays, 12 * 60, 14 * 60);

        Assert.True(ScheduleRules.Overlap(lunch, new AgendaSlot(Night, 1 << 2, 13 * 60, 15 * 60)));
        Assert.False(ScheduleRules.Overlap(lunch, new AgendaSlot(Night, 1 << 5, 13 * 60, 15 * 60)));
        Assert.False(ScheduleRules.Overlap(lunch, new AgendaSlot(Night, Weekdays, 14 * 60, 16 * 60)));
        Assert.True(ScheduleRules.Overlap(new AgendaSlot(Night, 1 << 4, 22 * 60, 13 * 60), new AgendaSlot(Promo, 1 << 5, 12 * 60, 14 * 60)));
        Assert.False(ScheduleRules.Overlap(
            lunch with { To = new DateOnly(2026, 12, 4) }, lunch with { From = new DateOnly(2026, 12, 7) }));
    }

    [Fact]
    public void A_running_slot_says_until_when()
    {
        var lunch = new AgendaSlot(Promo, Weekdays, 12 * 60, 14 * 60);

        Assert.Equal(At(3, 14), ScheduleRules.RunningUntil(lunch, At(3, 12, 30)));
        Assert.Null(ScheduleRules.RunningUntil(lunch, At(3, 9)));
        Assert.Null(ScheduleRules.RunningUntil(lunch with { Start = 0, End = AgendaSlot.DayMinutes, Days = AgendaSlot.AllDays }, At(3, 9)));
    }

    [Fact]
    public void A_screen_without_agenda_keeps_the_revision_it_had_and_an_agenda_changes_it()
    {
        var playlist = Guid.NewGuid();
        var agenda = Agenda.Write([new AgendaSlot(Promo, Weekdays, 12 * 60, 14 * 60)]);
        var without = ScreenRevision.Of("Accueil 1", playlist, 3, ScreenShape.Landscape);

        Assert.Equal(without, ScreenRevision.Of("Accueil 1", playlist, 3, ScreenShape.Landscape, "", _ => 1));
        Assert.NotEqual(without, ScreenRevision.Of("Accueil 1", playlist, 3, ScreenShape.Landscape, agenda, _ => 1));
        Assert.NotEqual(
            ScreenRevision.Of("Accueil 1", playlist, 3, ScreenShape.Landscape, agenda, _ => 1),
            ScreenRevision.Of("Accueil 1", playlist, 3, ScreenShape.Landscape, agenda, _ => 2));
    }
}
