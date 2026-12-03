using Linkivi.Host.Components.Home;
using Linkivi.Organizations.Contracts;
using Linkivi.Screens;
using Microsoft.Extensions.Localization;

namespace Linkivi.Integration.Tests.Home;

/// <summary>The rules of the home page that need no database (spec accueil.md, rules 8, 10 and 13).</summary>
public class HomeFormatTests
{
    private static readonly IStringLocalizer<HomeText> T = new KeysOnly();
    private static readonly TimeZoneInfo Zurich = TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich");
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 15, 16, 0, TimeSpan.FromHours(1));

    [Theory]
    [InlineData(45, "DurSeconds(45)")]
    [InlineData(12 * 60, "DurMinutes(12)")]
    [InlineData((2 * 3600) + (14 * 60), "DurHours(2,14)")]
    [InlineData((3 * 3600) + (5 * 60), "DurHours(3,05)")]
    [InlineData(3 * 86400, "DurDays(3)")]
    [InlineData(-5, "DurSeconds(0)")]
    public void A_silence_reads_in_its_largest_unit(int seconds, string expected) =>
        Assert.Equal(expected, HomeFormat.Since(TimeSpan.FromSeconds(seconds), T));

    [Theory]
    [InlineData(0, "EndsToday")]
    [InlineData(1, "EndsTomorrow")]
    [InlineData(2, "EndsIn(2)")]
    [InlineData(7, "EndsIn(7)")]
    [InlineData(-1, "EndedYesterday")]
    [InlineData(-3, "EndedAgo(3)")]
    public void The_end_of_a_content_is_said_from_today(int days, string expected)
    {
        var today = new DateOnly(2026, 12, 2);
        Assert.Equal(expected, HomeFormat.Ending(today.AddDays(days), today, T));
    }

    [Fact]
    public void An_activity_says_how_long_ago_then_the_day()
    {
        Assert.Equal("JustNow", HomeFormat.Ago(Now.AddSeconds(-20), Now, Zurich, T));
        Assert.Equal("MinutesAgo(12)", HomeFormat.Ago(Now.AddMinutes(-12), Now, Zurich, T));
        Assert.Equal("HoursAgo(3)", HomeFormat.Ago(Now.AddHours(-3), Now, Zurich, T));
        Assert.StartsWith("YesterdayAt(", HomeFormat.Ago(Now.AddDays(-1), Now, Zurich, T), StringComparison.Ordinal);
        Assert.StartsWith("WeekdayAt(", HomeFormat.Ago(Now.AddDays(-3), Now, Zurich, T), StringComparison.Ordinal);
        Assert.StartsWith("OnDateAt(", HomeFormat.Ago(Now.AddDays(-10), Now, Zurich, T), StringComparison.Ordinal);
    }

    [Fact]
    public void Three_names_at_most_then_an_ellipsis() =>
        Assert.Equal("Accueil 1, Accueil 2, Totem, …", HomeFormat.Names(["Accueil 1", "Accueil 2", "Totem", "Hall"]));

    [Fact]
    public void Right_now_shows_the_offline_screens_then_the_pending_ones_then_the_others_by_name()
    {
        var zone = new ZoneSummary(Guid.NewGuid(), "Siège", true);
        string[] names = ["Bureau", "Accueil", "Totem", "Hall", "Salle A", "Salle B", "Cafétéria"];
        var overview = new ScreenOverview(
            names.Select(n => new ZonedScreen(Row(n, n is "Hall" or "Totem" ? ScreenState.Offline : ScreenState.Online, n is "Salle B" or "Bureau"), zone)).ToList(),
            CanPublish: true,
            Publications: []);

        Assert.Equal(["Hall", "Totem", "Bureau", "Salle B", "Accueil", "Cafétéria"], overview.ToWatch.Select(s => s.Name));
        Assert.Equal(5, overview.Online);
        Assert.Equal(["Bureau", "Salle B"], overview.Pending.Select(s => s.Name));
    }

    [Fact]
    public void The_longest_silent_screen_comes_first_and_a_never_connected_one_last()
    {
        var zone = new ZoneSummary(Guid.NewGuid(), "Siège", true);
        var overview = new ScreenOverview(
            [
                new ZonedScreen(Row("Jamais", ScreenState.Offline, false), zone),
                new ZonedScreen(Row("Récent", ScreenState.Offline, false, Now.AddMinutes(-5)), zone),
                new ZonedScreen(Row("Ancien", ScreenState.Offline, false, Now.AddHours(-5)), zone),
            ],
            CanPublish: false,
            Publications: []);

        Assert.Equal(["Ancien", "Récent", "Jamais"], overview.Offline.Select(s => s.Screen.Name));
    }

    private static ScreenRow Row(string name, ScreenState state, bool pending, DateTimeOffset? seen = null) =>
        new(Guid.NewGuid(), name, state, new DeviceView(seen, null, null), null, ScreenShape.Landscape, null, pending);

    /// <summary>« Key(arg1,arg2) »: the tests read which text is chosen and with what.</summary>
    private sealed class KeysOnly : IStringLocalizer<HomeText>
    {
        public LocalizedString this[string name] => new(name, name);

        public LocalizedString this[string name, params object[] arguments] =>
            new(name, $"{name}({string.Join(",", arguments)})");

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
    }
}
