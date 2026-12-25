using System.Globalization;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Screens.Remote;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.RemoteSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>Putting a screen to sleep and waking it by hand (ecrans.md, rules 53, 54 and 59).</summary>
public class RemoteSleepTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task A_screen_sleeps_at_once_until_someone_wakes_it_and_the_pages_say_who_asked()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await ProAsync(host, Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        var (screen, token) = await PairAsync(host, owner, "Accueil 1", (await ZonesAsync(host, horizon))[0]);
        var device = Device(host, token);
        await AliveAsync(device);
        var before = await StateAsync(device);

        var window = await PageAsync(owner, $"/screens?sleep={screen}");
        var slept = await DoAsync(owner, RemoteAction.Sleep, screen, more: ("Until", "woken"));
        var asleep = await StateAsync(device);
        var page = await PageAsync(owner, slept.Headers.Location!.PathAndQuery);
        var tab = await PageAsync(owner, $"/screens?open={screen}&tab=remote");
        var woken = await DoAsync(owner, RemoteAction.Wake, screen);
        var awake = await StateAsync(device);
        var twice = await TextAsync(await DoAsync(owner, RemoteAction.Wake, screen));

        Assert.Contains("Jusqu’à ce que je le réveille", window, StringComparison.Ordinal);
        Assert.Contains("Jusqu’à demain 07:00", window, StringComparison.Ordinal);
        Assert.Null(before.Sleep);
        Assert.NotNull(asleep.Sleep);
        Assert.Null(asleep.Sleep.Until);
        Assert.NotEqual(before.Revision, asleep.Revision);
        Assert.Contains("« Accueil 1 » se met en veille.", page, StringComparison.Ordinal);
        Assert.Contains("En veille depuis", page, StringComparison.Ordinal);
        Assert.Contains("screen-shot is-sleep", page, StringComparison.Ordinal);
        Assert.Contains("Réveiller", page, StringComparison.Ordinal);
        Assert.Contains("Mise en veille · ", tab, StringComparison.Ordinal);
        Assert.Contains("data-command=\"Received\"", tab, StringComparison.Ordinal);
        Assert.Contains("done=RemoteWake", woken.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
        Assert.Null(awake.Sleep);
        Assert.Null(awake.AwakeUntil);
        Assert.Contains("Cet écran est déjà réveillé.", twice, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Until_tomorrow_ends_at_seven_in_the_company_s_time()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await ProAsync(host, Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        var (screen, token) = await PairAsync(host, owner, "Accueil 1", (await ZonesAsync(host, horizon))[0]);
        var device = Device(host, token);
        await AliveAsync(device);
        var zone = await InAsync(host, horizon, db => Task.FromResult(TimeZoneInfo.FindSystemTimeZoneById(db.Organizations.Single().TimeZone)));

        await DoAsync(owner, RemoteAction.Sleep, screen, more: ("Until", "morning"));
        var until = (await StateAsync(device)).Sleep?.Until;

        Assert.NotNull(until);
        var local = TimeZoneInfo.ConvertTime(until.Value, zone);
        Assert.Equal(new TimeSpan(7, 0, 0), local.TimeOfDay);
        Assert.Equal(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).Date.AddDays(1), local.Date);
        Assert.Contains("En veille jusqu’à demain 07:00", await PageAsync(owner, "/screens"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Put_back_to_sleep_during_a_programmed_night_a_screen_wakes_at_the_programmed_time()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await ProAsync(host, Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        var zoneId = (await ZonesAsync(host, horizon))[0];
        var (screen, token) = await PairAsync(host, owner, "Accueil 1", zoneId);
        var (other, otherToken) = await PairAsync(host, owner, "Accueil 2", zoneId);
        var (device, second) = (Device(host, token), Device(host, otherToken));
        var zone = await InAsync(host, horizon, db => Task.FromResult(TimeZoneInfo.FindSystemTimeZoneById(db.Organizations.Single().TimeZone)));
        // A standby under way that ends in three hours, and lasts twenty.
        var end = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime.AddHours(3);
        await SleepScheduleTests.SleepAsync(owner, "screens", [screen], ("hours-mode", "some"),
            ("start", end.AddHours(-20).ToString("HH:mm", CultureInfo.InvariantCulture)), ("end", end.ToString("HH:mm", CultureInfo.InvariantCulture)));
        await PublishScreensAsync(owner);
        await AliveAsync(device);
        await AliveAsync(second);

        var window = await PageAsync(owner, $"/screens?sleep={screen}");
        var without = await PageAsync(owner, $"/screens?sleep={other}");
        var whole = await PageAsync(owner, $"/screens?sleepzone={zoneId}");
        await DoAsync(owner, RemoteAction.Wake, screen);
        await DoAsync(owner, RemoteAction.Sleep, screen, more: ("Until", "schedule"));
        var asleep = await StateAsync(device);
        await DoAsync(owner, RemoteAction.Sleep, zoneId, zone: true, more: ("Until", "schedule"));

        Assert.Contains("Jusqu’au prochain réveil programmé (", window, StringComparison.Ordinal);
        Assert.DoesNotContain("réveil programmé", without, StringComparison.Ordinal);
        Assert.Contains("prochain réveil programmé de chaque écran", whole, StringComparison.Ordinal);
        Assert.Contains("Un écran sans veille programmée reste en veille", whole, StringComparison.Ordinal);
        Assert.Null(asleep.AwakeUntil);
        Assert.NotNull(asleep.Sleep?.Until);
        Assert.Equal(end.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            TimeZoneInfo.ConvertTime(asleep.Sleep.Until.Value, zone).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
        Assert.Equal(asleep.Sleep.Until, (await StateAsync(device)).Sleep?.Until);
        var waits = (await StateAsync(second)).Sleep;
        Assert.NotNull(waits);
        Assert.Null(waits.Until);
    }

    [Fact]
    public async Task A_sleep_the_screen_did_not_receive_in_a_minute_is_dropped_and_leaves_it_as_before()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await ProAsync(host, Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        var (screen, token) = await PairAsync(host, owner, "Accueil 1", (await ZonesAsync(host, horizon))[0]);
        var device = Device(host, token);
        await AliveAsync(device);
        await DoAsync(owner, RemoteAction.Sleep, screen);
        await AgeAsync(host, horizon);

        var state = await StateAsync(device);
        var tab = await PageAsync(owner, $"/screens?open={screen}&tab=remote");

        Assert.Null(state.Sleep);
        Assert.Contains("pas reçue par l’écran", tab, StringComparison.Ordinal);
        Assert.Equal([CommandState.Dropped], (await CommandsAsync(host, horizon)).Select(c => c.State));
    }

    [Fact]
    public async Task A_sleep_then_a_wake_both_lost_leave_the_screen_awake()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await ProAsync(host, Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        var (screen, token) = await PairAsync(host, owner, "Accueil 1", (await ZonesAsync(host, horizon))[0]);
        var device = Device(host, token);
        await AliveAsync(device);
        await DoAsync(owner, RemoteAction.Sleep, screen);
        await AgeAsync(host, horizon);
        // The wake is asked before anything drops the sleep: straight in the database, as if thirty seconds separated them.
        await InScreensAsync(host, horizon, async db =>
        {
            var row = await db.Screens.SingleAsync(TestContext.Current.CancellationToken);
            db.Commands.Add(new() { Id = Guid.CreateVersion7(), ScreenId = screen, Action = RemoteAction.Wake, AskedAt = DateTimeOffset.UtcNow, AskedBy = row.SleepBy!.Value, Undo = Standby.Of(row).Write() });
            new Standby(null, null, null, null).GiveTo(row);
            return await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        await PageAsync(owner, "/screens");
        var between = (await CommandsAsync(host, horizon)).Select(c => c.State).ToList();
        await AgeAsync(host, horizon);
        var state = await StateAsync(device);

        Assert.Equal([CommandState.Dropped, CommandState.Sent], between);
        Assert.Equal([CommandState.Dropped, CommandState.Dropped], (await CommandsAsync(host, horizon)).Select(c => c.State));
        Assert.Null(state.Sleep);
    }

    [Fact]
    public async Task Waking_during_a_programmed_standby_lasts_two_hours()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await ProAsync(host, Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        var (screen, token) = await PairAsync(host, owner, "Accueil 1", (await ZonesAsync(host, horizon))[0]);
        var device = Device(host, token);
        await SleepScheduleTests.SleepAsync(owner, "screens", [screen]);
        await PublishScreensAsync(owner);
        await AliveAsync(device);

        var tab = await PageAsync(owner, $"/screens?open={screen}&tab=remote");
        await DoAsync(owner, RemoteAction.Wake, screen);
        var awake = (await StateAsync(device)).AwakeUntil;

        Assert.Contains("Rallumer", tab, StringComparison.Ordinal);
        Assert.NotNull(awake);
        Assert.InRange(awake.Value - DateTimeOffset.UtcNow, TimeSpan.FromMinutes(118), TimeSpan.FromMinutes(120));
    }

    [Fact]
    public async Task The_screens_of_a_zone_sleep_together_and_the_offline_ones_are_told()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await ProAsync(host, Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        var zone = (await ZonesAsync(host, horizon))[0];
        var devices = new List<HttpClient>();
        foreach (var name in new[] { "Accueil 1", "Accueil 2" })
        {
            devices.Add(Device(host, (await PairAsync(host, owner, name, zone)).Token));
            await AliveAsync(devices[^1]);
        }

        var (off, _) = await PairAsync(host, owner, "Accueil 3", zone);

        var slept = await PageAsync(owner, (await DoAsync(owner, RemoteAction.Sleep, zone, zone: true)).Headers.Location!.PathAndQuery);
        var alone = await TextAsync(await DoAsync(owner, RemoteAction.Sleep, off));

        Assert.Contains("2 écrans se mettent en veille. 1 écran hors ligne n’a rien reçu.", slept, StringComparison.Ordinal);
        Assert.All(devices, d => Assert.NotNull(StateAsync(d).Result.Sleep));
        Assert.Contains("Cet écran est hors ligne : il n’a rien reçu.", alone, StringComparison.Ordinal);
    }
}
