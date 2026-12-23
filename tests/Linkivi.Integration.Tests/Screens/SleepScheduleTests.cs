using Linkivi.Integration.Tests.Accounts;
using Linkivi.Screens.Schedules;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>Putting screens on standby (ecrans.md, rules 41 to 48; accueil.md, rule 7 bis; ADR 0021).</summary>
public class SleepScheduleTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Paul = "paul@atlas.test";

    [Fact]
    public async Task A_published_standby_blacks_the_screen_shows_it_asleep_and_Rallumer_wakes_it_at_once()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var (own, _) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "Façade");
        var (screen, token) = await PairAsync(host, owner, "Hall", (await ZonesAsync(host, horizon))[0], own);
        var device = Device(host, token);

        var saved = await SleepAsync(owner, "screens", [screen]);
        await PublishScreensAsync(owner);
        var state = await StateAsync(device);
        await HeartbeatAsync(device, state.Revision);
        var schedules = await PageAsync(owner, "/schedules");
        var screens = await PageAsync(owner, "/screens");
        var home = await PageAsync(owner, "/");
        var dialog = await PageAsync(owner, $"/screens?open={screen}");
        var woken = await PostAsync(owner, $"/screens?open={screen}", "screen-wake");
        var awake = await StateAsync(device);
        var after = await PageAsync(owner, "/screens");

        Assert.EndsWith("&done=saved", saved.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
        var slot = Assert.Single(state.Slots!);
        Assert.True(slot.Sleep);
        Assert.Empty(slot.Images);
        Assert.Null(state.AwakeUntil);
        Assert.Contains("Veille", schedules, StringComparison.Ordinal);
        Assert.Contains("sched-color is-sleep", schedules, StringComparison.Ordinal);
        Assert.Contains("tag tag-sleep", screens, StringComparison.Ordinal);
        Assert.Contains("screen-shot is-sleep", screens, StringComparison.Ordinal);
        Assert.Contains("1 en veille", screens, StringComparison.Ordinal);
        Assert.Contains("data-stat=\"asleep\">1<", home, StringComparison.Ordinal);
        Assert.Contains("data-stat=\"online\">0 ", home, StringComparison.Ordinal);
        Assert.Contains("Rallumer jusqu’à", dialog, StringComparison.Ordinal);
        Assert.Contains("Ce navigateur affiche du noir", dialog, StringComparison.Ordinal);
        Assert.EndsWith($"/screens?done=Woken&screen={screen}", woken.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
        Assert.NotNull(awake.AwakeUntil);
        Assert.NotEqual(state.Revision, awake.Revision);
        Assert.Contains("Rallumé jusqu’à", after, StringComparison.Ordinal);
        Assert.DoesNotContain("tag tag-sleep", after, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Evenings_and_weekend_saves_two_standbys_on_all_screens_without_an_overlap_warning()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        await PairAsync(host, owner, "Hall", (await ZonesAsync(host, horizon))[0]);

        var window = await PageAsync(owner, "/schedules?new=true&kind=sleep&preset=evenings");
        var saved = await SleepAsync(owner, "all", [], ("preset", "evenings"), ("days-mode", "some"), ("day", "0"), ("day", "1"), ("day", "2"), ("day", "3"), ("day", "4"),
            ("hours-mode", "some"), ("start", "20:00"), ("end", "06:30"));
        var schedules = await InScreensAsync(host, horizon, db => db.Schedules.AsNoTracking().OrderBy(s => s.Days).ToListAsync(TestContext.Current.CancellationToken));

        Assert.Contains("Veille 94 h par semaine sur 1 écran.", window, StringComparison.Ordinal);
        Assert.EndsWith("&done=saved", saved.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
        Assert.Equal([(0b001_1111, 1200, 390), (0b110_0000, 0, 1440)], schedules.Select(s => (s.Days, s.Start, s.End)));
        Assert.All(schedules, s => Assert.Equal((ScheduleKind.Sleep, (Guid?)null, ScheduleTarget.All), (s.Kind, s.PlaylistId, s.Target)));
    }

    [Fact]
    public async Task Another_organization_cannot_switch_a_screen_back_on()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await host.VerifiedAccountAsync(Paul, "Atlas");
        var owner = await host.SignedInClientAsync(Owner);
        var (screen, _) = await PairAsync(host, owner, "Hall", (await ZonesAsync(host, horizon))[0]);
        await SleepAsync(owner, "all", []);
        await PublishScreensAsync(owner);
        var paul = await host.SignedInClientAsync(Paul);

        var refused = await PostAsync(paul, $"/screens?open={screen}", "screen-wake");
        var kept = await InScreensAsync(host, horizon, db => db.Screens.AsNoTracking().SingleAsync(s => s.Id == screen, TestContext.Current.CancellationToken));

        Assert.NotEqual(System.Net.HttpStatusCode.Redirect, refused.StatusCode);
        Assert.Null(kept.AwakeUntil);
    }

    /// <summary>« Mettre en veille », every day all day unless the fields say otherwise.</summary>
    internal static Task<HttpResponseMessage> SleepAsync(HttpClient client, string target, Guid[] targets, params (string Key, string Value)[] fields) =>
        PostAsync(client, "/schedules?new=true", "schedule",
            [("kind", "sleep"), ("target", target), .. targets.Select(t => (target == "zones" ? "zone" : "screen", t.ToString())),
             ("period-mode", "none"), .. fields.Any(f => f.Key == "hours-mode") ? fields : [("hours-mode", "all"), .. fields]]);
}
