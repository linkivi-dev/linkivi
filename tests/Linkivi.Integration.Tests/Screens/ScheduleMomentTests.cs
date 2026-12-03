using Linkivi.Screens.Pages;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>The day and hour typed in « Programmer la publication », in the company's time zone (spec ecrans.md, rule 21).</summary>
public class ScheduleMomentTests
{
    private static readonly TimeZoneInfo Zurich = TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich");

    [Fact]
    public void The_moment_typed_is_read_in_the_company_time_zone_and_kept_in_utc()
    {
        var winter = ScheduleMoment.Parse("2026-12-24", "08:00", Zurich);
        var summer = ScheduleMoment.Parse("2027-07-01", "08:00", Zurich);

        Assert.Equal(new DateTimeOffset(2026, 12, 24, 7, 0, 0, TimeSpan.Zero), winter);
        Assert.Equal(TimeSpan.Zero, winter!.Value.Offset);
        Assert.Equal(new DateTimeOffset(2027, 7, 1, 6, 0, 0, TimeSpan.Zero), summer);
        Assert.Equal("2026-12-24", ScheduleMoment.Day(winter.Value, Zurich));
        Assert.Equal("08:00", ScheduleMoment.Time(winter.Value, Zurich));
    }

    [Theory]
    [InlineData(null, "08:00")]
    [InlineData("2026-12-24", null)]
    [InlineData("24.12.2026", "08:00")]
    [InlineData("2026-12-24", "8h")]
    public void A_missing_or_unreadable_moment_is_refused(string? day, string? time) =>
        Assert.Null(ScheduleMoment.Parse(day, time, Zurich));

    [Fact]
    public void An_hour_skipped_by_the_clock_change_becomes_the_first_hour_after_it() =>
        Assert.Equal(new DateTimeOffset(2027, 3, 28, 1, 0, 0, TimeSpan.Zero), ScheduleMoment.Parse("2027-03-28", "02:30", Zurich));
}
