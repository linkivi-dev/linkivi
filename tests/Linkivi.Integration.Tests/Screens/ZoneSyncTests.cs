using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>Synchronized screens of a zone (organisations.md, rule 21 bis; players.md, rules 28 to 30; ADR 0026).</summary>
public class ZoneSyncTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task The_default_zone_synchronized_reaches_its_screens_at_the_next_publish_with_the_server_clock()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (playlist, _) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "Façade");
        var (_, token) = await PairAsync(host, owner, "Hall", zone, playlist);
        var device = Device(host, token);
        var before = await StateAsync(device);

        var turned = await PostAsync(owner, "/organization/zones", "zone-sync", ("sync", $"{zone}:on"));
        var page = await PageAsync(owner, $"/organization/zones?synced=on&zone={zone}");
        var waiting = await StateAsync(device);
        var screens = await PageAsync(owner, "/screens");
        var start = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        await PublishScreensAsync(owner);
        var synced = await StateAsync(device);
        var end = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        await PostAsync(owner, "/organization/zones", "zone-sync", ("sync", $"{zone}:off"));
        await PublishScreensAsync(owner);
        var alone = await StateAsync(device);

        Assert.Equal($"/organization/zones?synced=on&zone={zone}", turned.Headers.Location?.PathAndQuery);
        Assert.Contains("aria-checked=\"true\"", page, StringComparison.Ordinal);
        Assert.Contains("seront synchronisés au prochain « Publier »", page, StringComparison.Ordinal);
        Assert.Equal((before.Revision, null), (waiting.Revision, waiting.Sync));
        Assert.Contains("class=\"screen-pending\"", screens, StringComparison.Ordinal);
        Assert.True(synced.Sync);
        Assert.NotEqual(before.Revision, synced.Revision);
        Assert.InRange(synced.ServerTime!.Value, start - 1000, end + 1000);
        Assert.Equal((before.Revision, null, null), (alone.Revision, alone.Sync, alone.ServerTime));
    }

    [Fact]
    public async Task Only_the_owner_and_the_administrators_synchronize_a_zone()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var editor = await host.VerifiedAccountAsync("leo@horizon-sa.test", "Léo");
        await AddMemberAsync(host, horizon, editor, MemberRole.Editor);
        var client = await host.SignedInClientAsync("leo@horizon-sa.test");

        await PostAsync(client, "/organization/zones", "zone-sync", ("sync", $"{zone}:on"));

        Assert.False(await InAsync(host, horizon, db => db.Zones.Where(z => z.Id == zone).Select(z => z.SyncScreens).SingleAsync(TestContext.Current.CancellationToken)));
    }
}
