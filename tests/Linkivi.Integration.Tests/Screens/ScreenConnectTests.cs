using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations.Contracts;
using Linkivi.Screens;
using Linkivi.Screens.Player;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>« Connecter un écran »: the code checked at its 6th digit, what the device says, the name and the format (ecrans.md, rules 2 to 3 ter).</summary>
public class ScreenConnectTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Viewer = "paul@atlas.test";

    [Fact]
    public async Task The_code_is_checked_without_being_used_and_tells_what_the_device_is()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var portrait = await DescribedCodeAsync(host, new PairingDevice("browser", 1080, 1920));
        var bare = await RequestCodeAsync(host);

        var found = await CheckAsync(owner, portrait.Code);
        var unknown = await CheckAsync(owner, bare.Code);
        var wrong = await CheckAsync(owner, "000000");

        Assert.True(found.GetProperty("found").GetBoolean());
        Assert.Equal("Écran trouvé", found.GetProperty("title").GetString());
        Assert.Equal("Navigateur · 1080 × 1920", found.GetProperty("detail").GetString());
        Assert.True(found.GetProperty("portrait").GetBoolean());
        Assert.Equal("", unknown.GetProperty("detail").GetString());
        Assert.Equal(JsonValueKind.Null, unknown.GetProperty("portrait").ValueKind);
        Assert.False(wrong.GetProperty("found").GetBoolean());
        Assert.Equal("Ce code n’est pas valable", wrong.GetProperty("title").GetString());
        Assert.Contains("le code change toutes les 30 minutes", wrong.GetProperty("detail").GetString(), StringComparison.Ordinal);
        Assert.Equal(2, await InScreensAsync(host, horizon, db => db.PairingRequests.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task Refused_checks_count_toward_the_limit_and_a_viewer_cannot_check()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Viewer, "Atlas"), MemberRole.Viewer);
        var owner = await host.SignedInClientAsync(Owner);
        var viewer = await host.SignedInClientAsync(Viewer);
        var valid = await RequestCodeAsync(host);

        var denied = await viewer.GetAsync(new Uri($"/screens/code?value={valid.Code}", UriKind.Relative), TestContext.Current.CancellationToken);
        for (var refusal = 0; refusal < CodeAttempts.MaxRefusals; refusal++)
        {
            await CheckAsync(owner, "000000");
        }

        var blocked = await CheckAsync(owner, valid.Code);

        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        Assert.False(blocked.GetProperty("found").GetBoolean());
        Assert.Equal("Trop de codes refusés. Réessayez dans 10 minutes.", blocked.GetProperty("title").GetString());
    }

    [Fact]
    public async Task A_device_says_only_what_makes_sense()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));

        var odd = await DescribedCodeAsync(host, new PairingDevice("toaster", 0, 99_999));
        var android = await DescribedCodeAsync(host, new PairingDevice("android", 3840, 2160));

        var requests = await InScreensAsync(host, horizon, db => db.PairingRequests.ToListAsync(TestContext.Current.CancellationToken));
        var first = requests.Single(r => r.Code == odd.Code);
        var second = requests.Single(r => r.Code == android.Code);
        Assert.Equal((null, null, null), (first.Device, first.Width, first.Height));
        Assert.Equal(("android", 3840, 2160), (second.Device, second.Width, second.Height));
    }

    [Fact]
    public async Task The_name_is_proposed_from_the_zone_and_the_format_is_set_at_connection()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var hall = await AddZoneAsync(host, horizon, "Hall");
        var owner = await host.SignedInClientAsync(Owner);
        await PairAsync(host, owner, "Hall 1", hall);
        var code = await RequestCodeAsync(host);

        var window = await PageAsync(owner, $"/screens?connect=true&keep-zone={hall}");
        var response = await PostAsync(owner, "/screens?connect=true", "connect-screen",
            ("Input.Code", code.Code), ("Input.Name", "Hall 2"), ("Input.ZoneId", hall.ToString()), ("Input.PlaylistId", ""),
            ("Input.Orientation", "Portrait"), ("Input.Rotation", "CounterClockwise"));
        var location = response.Headers.Location!.PathAndQuery;
        var done = await PageAsync(owner, location);

        Assert.Contains("value=\"Hall 2\"", window, StringComparison.Ordinal);
        Assert.StartsWith("/screens?connected=", location, StringComparison.Ordinal);
        Assert.Contains("« Hall 2 » est connecté.", done, StringComparison.Ordinal);
        Assert.Contains("Connecter un autre écran", done, StringComparison.Ordinal);
        Assert.Contains($"keep-zone={hall}", done, StringComparison.Ordinal);
        Assert.Contains("keep-portrait=true", done, StringComparison.Ordinal);
        var screen = await InScreensAsync(host, horizon, db => db.Screens.SingleAsync(s => s.Name == "Hall 2", TestContext.Current.CancellationToken));
        Assert.Equal((ScreenOrientation.Portrait, ScreenRotation.CounterClockwise), (screen.Orientation, screen.Rotation));
        Assert.Equal((ScreenOrientation.Portrait, ScreenRotation.CounterClockwise), (screen.PublishedOrientation, screen.PublishedRotation));
    }

    private static async Task<PairingCode> DescribedCodeAsync(AccountsHost host, PairingDevice device)
    {
        var response = await host.CreateClient().PostAsJsonAsync(new Uri("/api/player/v1/pairing", UriKind.Relative), device, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<PairingCode>(TestContext.Current.CancellationToken))!;
    }

    private static async Task<JsonElement> CheckAsync(HttpClient client, string code) =>
        await client.GetFromJsonAsync<JsonElement>(new Uri($"/screens/code?value={code}", UriKind.Relative), TestContext.Current.CancellationToken);
}
