using System.Net;
using Linkivi.Organizations.Contracts;
using Linkivi.Screens.Updates;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;
using static Linkivi.Integration.Tests.Screens.UpdateSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>Réglages › Mise à jour des players: what it says, who may update, the way to it (ecrans.md, rules 62 to 65 and 68).</summary>
public class PlayerUpdatePageTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Paul = "paul@atlas.test";

    [Fact]
    public async Task Each_device_says_what_it_can_do()
    {
        await using var host = await HostAsync(postgres);
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var zone = (await ZonesAsync(host, horizon))[0];
        var (auto, _) = await LateAndroidAsync(host, owner, "Accueil 1", zone, "auto", "Android 14");
        var (old, _) = await LateAndroidAsync(host, owner, "Accueil 2", zone, null, null);
        var (setup, _) = await LateAndroidAsync(host, owner, "Accueil 3", zone, "setup", "Android 13");
        var (store, _) = await LateAndroidAsync(host, owner, "Accueil 4", zone, "store", "Android 12");
        var (browser, token) = await PairAsync(host, owner, "Accueil 5", zone);
        await BeatAsync(Device(host, token), "web", "1.0", null);
        var (oldPi, piToken) = await PairAsync(host, owner, "Accueil 6", zone);
        await BeatAsync(Device(host, piToken), "raspberry", "1.0.412", null);
        var (never, _) = await PairAsync(host, owner, "Accueil 7", zone);

        var page = await PageAsync(owner, "/settings/updates");
        var news = await PageAsync(owner, "/settings/updates?news=true");
        var refused = await TextAsync(await UpdateAsync(owner, old));

        Assert.Equal(
            ["Available", "TooOld", "Setup", "Store", "Browser", "TooOld", "NeverConnected"],
            new[] { auto, old, setup, store, browser, oldPi, never }.Select(s => LineOf(page, s)));
        Assert.Contains("Android 14", page, StringComparison.Ordinal);
        Assert.Contains("Une seule fois, sur l’appareil : réglages cachés, Actions, « Installer ».", page, StringComparison.Ordinal);
        Assert.Contains("Se mettra à jour seul cette nuit.", page, StringComparison.Ordinal);
        Assert.Contains($"Version {New} · 24 décembre 2026", page, StringComparison.Ordinal);
        Assert.Contains("4 players à mettre à jour", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Tout mettre à jour", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Redémarrage du player à distance", page, StringComparison.Ordinal);
        Assert.Contains("Redémarrage du player à distance", news, StringComparison.Ordinal);
        Assert.Contains("Aucun player à mettre à jour maintenant.", refused, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Both_versions_are_named_when_the_devices_are_not_offered_the_same()
    {
        await using var host = await HostAsync(postgres, raspberry: "1.0.479");
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var zone = (await ZonesAsync(host, horizon))[0];
        await LateAndroidAsync(host, owner, "Accueil 1", zone, "auto", "Android 14");
        await LatePiAsync(host, owner, "Accueil 2", zone);

        var page = await PageAsync(owner, "/settings/updates");

        Assert.Contains($"Version {New} (Android), 1.0.479 (Raspberry Pi)", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Late_players_come_first_and_the_others_are_folded_from_eleven_on()
    {
        await using var host = await HostAsync(postgres);
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var zone = (await ZonesAsync(host, horizon))[0];
        for (var i = 1; i < 10; i++)
        {
            var (_, token) = await PairAsync(host, owner, $"Accueil {i}", zone);
            await BeatAsync(Device(host, token), "raspberry", New);
        }

        var (late, _) = await LatePiAsync(host, owner, "Salle 1", zone);
        var ten = await PageAsync(owner, "/settings/updates");
        var siege = await AddZoneAsync(host, horizon, "Siège");
        var (other, _) = await LatePiAsync(host, owner, "Salle 2", siege);
        var (never, _) = await PairAsync(host, owner, "Accueil 0", zone);
        var eleven = await PageAsync(owner, "/settings/updates");

        Assert.DoesNotContain("player-more", ten, StringComparison.Ordinal);
        Assert.DoesNotContain("Raspberry Pi · ", ten, StringComparison.Ordinal);
        Assert.True(ten.IndexOf($"data-player=\"{late}\"", StringComparison.Ordinal) < ten.IndexOf("data-line=\"Current\"", StringComparison.Ordinal));
        Assert.Contains("9 players à jour", eleven, StringComparison.Ordinal);
        Assert.Contains("Raspberry Pi · Siège", eleven, StringComparison.Ordinal);
        Assert.Contains("Tout mettre à jour (2)", eleven, StringComparison.Ordinal);
        int[] order = [.. new[] { $"data-player=\"{late}\"", $"data-player=\"{other}\"", $"data-player=\"{never}\"", "player-more" }.Select(mark => eleven.IndexOf(mark, StringComparison.Ordinal))];
        Assert.DoesNotContain(-1, order);
        Assert.Equal(order.Order(), order);
    }

    [Fact]
    public async Task The_marks_lead_to_the_tab_and_go_once_everything_is_up_to_date()
    {
        await using var host = await HostAsync(postgres);
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var (screen, device) = await LatePiAsync(host, owner, "Accueil 1", (await ZonesAsync(host, horizon))[0]);

        var late = await PageAsync(owner, "/");
        var window = await PageAsync(owner, $"/screens?open={screen}&tab=remote");
        await BeatAsync(device, "raspberry", New);
        var current = await PageAsync(owner, "/");
        var page = await PageAsync(owner, "/settings/updates");

        Assert.Contains("href=\"/settings/updates\"", late, StringComparison.Ordinal);
        Assert.Contains("1 player à mettre à jour", late, StringComparison.Ordinal);
        Assert.Contains($"La {New} est disponible", window, StringComparison.Ordinal);
        Assert.DoesNotContain("à mettre à jour", current, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/settings/updates\"", current, StringComparison.Ordinal);
        Assert.Contains("Tous vos players sont à jour", page, StringComparison.Ordinal);
        Assert.Equal("Current", LineOf(page, screen));
    }

    [Fact]
    public async Task An_editor_updates_the_players_of_their_zones_and_a_viewer_only_reads()
    {
        await using var host = await HostAsync(postgres);
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var siege = await AddZoneAsync(host, horizon, "Siège");
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Paul, "Atlas"), MemberRole.Editor, accueil);
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync("lea@atlas.test", "Atlas"), MemberRole.Viewer);
        var owner = await host.SignedInClientAsync(Owner);
        var (hall, _) = await LatePiAsync(host, owner, "Hall", accueil);
        var (meeting, _) = await LatePiAsync(host, owner, "Salle de réunion", siege);
        var editor = await host.SignedInClientAsync(Paul);
        var viewer = await host.SignedInClientAsync("lea@atlas.test");

        var seen = await PageAsync(editor, "/settings/updates");
        var outside = await UpdateAsync(editor, meeting);
        var all = await UpdateAllAsync(editor);
        var read = await PageAsync(viewer, "/settings/updates");
        var refused = await UpdateAsync(viewer, hall);

        Assert.Equal(("Available", ""), (LineOf(seen, hall), LineOf(seen, meeting)));
        Assert.Contains("1 player à mettre à jour", seen, StringComparison.Ordinal);
        Assert.Null(outside.Headers.Location);
        Assert.Equal($"/settings/updates?started=1&screen={hall}", all.Headers.Location?.PathAndQuery);
        Assert.DoesNotContain("Raspberry Pi · ", seen, StringComparison.Ordinal);
        Assert.Contains("Raspberry Pi · Siège", read, StringComparison.Ordinal);
        Assert.Contains("Mise à jour disponible", read, StringComparison.Ordinal);
        Assert.Contains("Vous voyez les versions.", read, StringComparison.Ordinal);
        Assert.DoesNotContain("nav-count", read, StringComparison.Ordinal);
        Assert.DoesNotContain("form=\"player-update\"", read, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal([hall], await InScreensAsync(host, horizon, db => db.Updates.Select(u => u.ScreenId).ToListAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task Another_organization_sees_and_changes_nothing()
    {
        await using var host = await HostAsync(postgres);
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var atlas = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Paul, "Atlas"));
        var owner = await host.SignedInClientAsync(Owner);
        var paul = await host.SignedInClientAsync(Paul);
        var (screen, device) = await LatePiAsync(host, owner, "Accueil 1", (await ZonesAsync(host, horizon))[0]);
        var (_, other) = await LatePiAsync(host, paul, "Atlas 1", (await ZonesAsync(host, atlas))[0]);
        await UpdateAsync(owner, screen);
        var order = await TakeAsync(host, horizon, screen, device);

        var page = await PageAsync(paul, "/settings/updates");
        var asked = await UpdateAsync(paul, screen);
        var told = await TellAsync(other, order, "failed", reason: "download");

        Assert.Equal("", LineOf(page, screen));
        Assert.Null(asked.Headers.Location);
        Assert.Equal(HttpStatusCode.NotFound, told.StatusCode);
        Assert.Equal(UpdateState.Sent, (await UpdateOfAsync(host, horizon, screen)).State);
        Assert.Empty(await InScreensAsync(host, atlas, db => db.Updates.ToListAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task A_replaced_device_forgets_the_update_of_the_one_before()
    {
        await using var host = await HostAsync(postgres);
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var (screen, _) = await LatePiAsync(host, owner, "Accueil 1", (await ZonesAsync(host, horizon))[0]);
        await UpdateAsync(owner, screen);

        await ReplaceDeviceTests.ReplaceAsync(owner, screen, (await RequestCodeAsync(host)).Code);

        Assert.Equal("NeverConnected", LineOf(await PageAsync(owner, "/settings/updates"), screen));
        Assert.Empty(await InScreensAsync(host, horizon, db => db.Updates.ToListAsync(TestContext.Current.CancellationToken)));
    }
}
