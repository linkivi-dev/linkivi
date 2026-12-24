using System.Net;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations.Contracts;
using Linkivi.Organizations.Journal;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Home.HomeSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>« Remplacer l'appareil » (spec ecrans.md, rules 10 bis to 10 quater).</summary>
public class ReplaceDeviceTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    private const string Viewer = "paul@horizon-sa.test";

    [Fact]
    public async Task A_new_device_takes_the_place_of_the_old_one_and_the_screen_keeps_everything()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (playlist, _) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "Façade");
        var (screen, token) = await PairAsync(host, owner, "Hall", zone, playlist);
        await SaveAsync(owner, screen, await ScreenVersionAsync(host, horizon, screen), "Hall", zone, playlist, ("Input.Orientation", "Portrait"));
        await PublishScreensAsync(owner);
        var old = Device(host, token);
        var before = await StateAsync(old);
        var code = await RequestCodeAsync(host);

        var window = await PageAsync(owner, $"/screens?replace={screen}");
        var replaced = await ReplaceAsync(owner, screen, code.Code);
        var fresh = await StateAsync(Device(host, code.Secret));
        var refused = await old.GetAsync(new Uri("/api/player/v1/state", UriKind.Relative), TestContext.Current.CancellationToken);
        var screens = await InScreensAsync(host, horizon, db => db.Screens.CountAsync(TestContext.Current.CancellationToken));
        var after = await PageAsync(owner, $"/screens?open={screen}&done=Replaced");
        var actions = await InAsync(host, horizon, db => db.JournalEntries.OrderBy(e => e.At).Select(e => e.Action).ToListAsync(TestContext.Current.CancellationToken));
        var home = Flat(await PageAsync(owner, "/"));

        Assert.Contains("Remplacer l'appareil de « Hall »", window, StringComparison.Ordinal);
        Assert.Contains("data-replace", window, StringComparison.Ordinal);
        Assert.Equal($"/screens?open={screen}&done=Replaced", replaced.Headers.Location?.PathAndQuery);
        Assert.Equal((before.Name, before.Revision, before.Orientation, before.Rotation), (fresh.Name, fresh.Revision, fresh.Orientation, fresh.Rotation));
        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        Assert.Equal(1, screens);
        Assert.Contains("« Hall » utilise maintenant le nouvel appareil.", after, StringComparison.Ordinal);
        Assert.Contains("value=\"Portrait\" checked", after, StringComparison.Ordinal);
        Assert.Equal(JournalAction.ScreenDeviceReplaced, actions[^1]);
        Assert.Contains("a remplacé l'appareil de l'écran « Hall »", home, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_wrong_code_changes_nothing_and_says_so_in_the_window()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (screen, token) = await PairAsync(host, owner, "Hall", zone);

        var refused = await ReplaceAsync(owner, screen, "000000");
        var page = await refused.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var state = await Device(host, token).GetAsync(new Uri("/api/player/v1/state", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
        Assert.Contains("code-field invalid", page, StringComparison.Ordinal);
        Assert.Contains("data-replace", page, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, state.StatusCode);
    }

    [Fact]
    public async Task A_viewer_cannot_replace_a_device()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (screen, _) = await PairAsync(host, owner, "Hall", zone);
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Viewer, "Atlas"), MemberRole.Viewer);
        var viewer = await host.SignedInClientAsync(Viewer);

        var window = await PageAsync(viewer, $"/screens?replace={screen}");
        var opened = await PageAsync(viewer, $"/screens?open={screen}");

        Assert.DoesNotContain("data-replace", window, StringComparison.Ordinal);
        Assert.DoesNotContain("?replace=", opened, StringComparison.Ordinal);
    }

    internal static Task<HttpResponseMessage> ReplaceAsync(HttpClient client, Guid screen, string code) =>
        PostAsync(client, $"/screens?replace={screen}", "replace-device", ("Input.Code", code));
}
