using System.Net;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Screens;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>A device shows a code, someone types it, the device gets its screen (spec ecrans.md, rules 1 to 5 and 10; ADR 0010).</summary>
public class ScreenPairingTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task A_typed_code_turns_the_device_secret_into_the_token_of_a_new_screen()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var owner = await host.SignedInClientAsync(Owner);
        var code = await RequestCodeAsync(host);
        var device = Device(host, code.Secret);
        var waiting = await device.GetStringAsync(new Uri("/api/player/v1/pairing", UriKind.Relative), TestContext.Current.CancellationToken);

        var response = await ConnectAsync(owner, $"{code.Code[..3]} {code.Code[3..]}", " Accueil 1 ", accueil);
        var paired = await device.GetStringAsync(new Uri("/api/player/v1/pairing", UriKind.Relative), TestContext.Current.CancellationToken);
        var state = await StateAsync(device);
        var page = await PageAsync(owner, response.Headers.Location!.PathAndQuery);

        Assert.Matches("^[1-9][0-9]{5}$", code.Code);
        Assert.InRange(code.ExpiresAt - DateTimeOffset.UtcNow, TimeSpan.FromMinutes(29), TimeSpan.FromMinutes(30));
        Assert.Equal("""{"paired":false}""", waiting);
        Assert.Equal("""{"paired":true}""", paired);
        Assert.Equal("Accueil 1", state.Name);
        Assert.Empty(state.Images);
        Assert.Contains("« Accueil 1 » est connecté.", page, StringComparison.Ordinal);
        Assert.Contains("Jamais connecté", page, StringComparison.Ordinal);
        Assert.Contains("Hors ligne", page, StringComparison.Ordinal);
        var screen = await InScreensAsync(host, horizon, db => db.Screens.SingleAsync(TestContext.Current.CancellationToken));
        Assert.Equal(Linkivi.Screens.ScreenTokens.Hash(code.Secret), screen.TokenHash);
        Assert.Equal(accueil, screen.ZoneId);
        Assert.Equal(0, await InScreensAsync(host, horizon, db => db.PairingRequests.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task A_wrong_expired_or_used_code_gets_the_same_message_and_ten_refusals_make_the_person_wait()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var used = await RequestCodeAsync(host);
        await ConnectAsync(owner, used.Code, "Accueil 1", zone);
        var expired = await RequestCodeAsync(host);
        await InScreensAsync(host, horizon, db => db.PairingRequests.Where(r => r.Code == expired.Code)
            .ExecuteUpdateAsync(set => set.SetProperty(r => r.ExpiresAt, DateTimeOffset.UtcNow.AddSeconds(-1)), TestContext.Current.CancellationToken));

        var again = await TextAsync(await ConnectAsync(owner, used.Code, "Accueil 2", zone));
        var late = await TextAsync(await ConnectAsync(owner, expired.Code, "Accueil 2", zone));
        var wrong = await TextAsync(await ConnectAsync(owner, "12345", "Accueil 2", zone));
        for (var refusal = 4; refusal < CodeAttempts.MaxRefusals; refusal++)
        {
            await ConnectAsync(owner, "000000", "Accueil 2", zone);
        }

        var tenth = await TextAsync(await ConnectAsync(owner, "000000", "Accueil 2", zone));
        var valid = await RequestCodeAsync(host);
        var blocked = await TextAsync(await ConnectAsync(owner, valid.Code, "Accueil 2", zone));

        Assert.All(new[] { again, late, wrong }, page => Assert.Contains("Ce code n’est pas valable", page, StringComparison.Ordinal));
        Assert.Contains("le code change toutes les 30 minutes.", wrong, StringComparison.Ordinal);
        Assert.Contains("Trop de codes refusés. Réessayez dans 10 minutes.", tenth, StringComparison.Ordinal);
        Assert.Contains("Trop de codes refusés.", blocked, StringComparison.Ordinal);
        Assert.Equal(1, await InScreensAsync(host, horizon, db => db.Screens.CountAsync(TestContext.Current.CancellationToken)));
        Assert.Equal(HttpStatusCode.NotFound, (await Device(host, expired.Secret).GetAsync(new Uri("/api/player/v1/pairing", UriKind.Relative), TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task A_deleted_screen_leaves_its_device_with_a_worthless_token()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var (screen, token) = await PairAsync(host, owner, "Accueil 1", (await ZonesAsync(host, horizon))[0]);
        var device = Device(host, token);

        var deleted = await DeleteAsync(owner, screen);
        var state = await device.GetAsync(new Uri("/api/player/v1/state", UriKind.Relative), TestContext.Current.CancellationToken);
        var heartbeat = await HeartbeatAsync(device, null);
        var pairing = await device.GetAsync(new Uri("/api/player/v1/pairing", UriKind.Relative), TestContext.Current.CancellationToken);
        var stranger = await Device(host, "not-a-token").GetAsync(new Uri("/api/player/v1/state", UriKind.Relative), TestContext.Current.CancellationToken);
        var anonymous = await host.CreateClient().GetAsync(new Uri("/api/player/v1/state", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal("/screens?done=Deleted", deleted.Headers.Location?.PathAndQuery);
        Assert.Equal(HttpStatusCode.Unauthorized, state.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, heartbeat.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, pairing.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, stranger.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(0, await InScreensAsync(host, horizon, db => db.Contacts.CountAsync(TestContext.Current.CancellationToken)));
    }

    internal static async Task<List<Guid>> ZonesAsync(AccountsHost host, Guid organization) =>
        await InAsync(host, organization, db => db.Zones.OrderByDescending(z => z.IsDefault).Select(z => z.Id).ToListAsync(TestContext.Current.CancellationToken));
}
