using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Screens.Player;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>What the server gives the Raspberry Pi player (players.md, rules 31, 32 and 40; ADR 0028): package, version, install script.</summary>
public class RaspberryPiTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task The_newest_package_put_on_the_server_is_downloaded_with_its_version()
    {
        var folder = Directory.CreateTempSubdirectory("linkivi-pi-").FullName;
        await File.WriteAllBytesAsync(Path.Combine(folder, "linkivi-player_1.0.9_all.deb"), [1, 2], TestContext.Current.CancellationToken);
        await File.WriteAllBytesAsync(Path.Combine(folder, "linkivi-player_1.0.12_all.deb"), [1, 2, 3], TestContext.Current.CancellationToken);
        await File.WriteAllBytesAsync(Path.Combine(folder, "autre_9.9.9_all.deb"), [1], TestContext.Current.CancellationToken);
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync(), ("RaspberryPi:Folder", folder));
        var client = host.CreateClient();

        var package = await client.GetAsync(new Uri("/raspberrypi", UriKind.Relative), TestContext.Current.CancellationToken);
        var offered = await client.GetFromJsonAsync<JsonElement>(new Uri("/raspberrypi/version", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, package.StatusCode);
        Assert.Equal("application/vnd.debian.binary-package", package.Content.Headers.ContentType?.MediaType);
        Assert.Equal("linkivi-player_1.0.12_all.deb", package.Content.Headers.ContentDisposition?.FileNameStar ?? package.Content.Headers.ContentDisposition?.FileName);
        Assert.Equal(3, (await package.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken)).Length);
        Assert.Equal("1.0.12", offered.GetProperty("version").GetString());
        Assert.Equal(3, offered.GetProperty("size").GetInt64());
        Directory.Delete(folder, recursive: true);
    }

    [Fact]
    public async Task Without_a_package_nothing_is_offered()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var client = host.CreateClient();

        var package = await client.GetAsync(new Uri("/raspberrypi", UriKind.Relative), TestContext.Current.CancellationToken);
        var version = await client.GetAsync(new Uri("/raspberrypi/version", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, package.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, version.StatusCode);
    }

    [Fact]
    public async Task The_install_script_points_to_the_server_that_serves_it()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Host = "app.horizon.test:8443";

        var response = await client.GetAsync(new Uri("/raspberrypi/install", UriKind.Relative), TestContext.Current.CancellationToken);
        var script = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.StartsWith("#!/bin/bash", script, StringComparison.Ordinal);
        Assert.Contains("SERVER=\"${LINKIVI_SERVER:-http://app.horizon.test:8443}\"", script, StringComparison.Ordinal);
        Assert.DoesNotContain("@@SERVER@@", script, StringComparison.Ordinal);
    }

    [Fact]
    public void A_forged_host_never_reaches_the_script()
    {
        Assert.Null(RaspberryPiPackage.InstallScript("https", new Microsoft.AspNetCore.Http.HostString("a.test\";rm -rf /;\"")));
        Assert.Null(RaspberryPiPackage.InstallScript("ftp", new Microsoft.AspNetCore.Http.HostString("a.test")));
        Assert.NotNull(RaspberryPiPackage.InstallScript("https", new Microsoft.AspNetCore.Http.HostString("app.linkivi.ch")));
    }

    [Fact]
    public async Task A_raspberry_pi_says_what_it_is_when_asking_for_a_code_and_in_its_signs_of_life()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var response = await host.CreateClient().PostAsJsonAsync(
            new Uri("/api/player/v1/pairing", UriKind.Relative), new PairingDevice("raspberry", 1920, 1080), TestContext.Current.CancellationToken);
        var code = (await response.Content.ReadFromJsonAsync<PairingCode>(TestContext.Current.CancellationToken))!;

        var check = await owner.GetFromJsonAsync<JsonElement>(new Uri($"/screens/code?value={code.Code}", UriKind.Relative), TestContext.Current.CancellationToken);
        await ConnectAsync(owner, code.Code, "Hall 2", zone);
        var device = Device(host, code.Secret);
        await device.PostAsJsonAsync(
            new Uri("/api/player/v1/heartbeat", UriKind.Relative), new PlayerHeartbeat("raspberry", "1.0.12", (await StateAsync(device)).Revision), TestContext.Current.CancellationToken);
        var screens = await PageAsync(owner, "/screens");

        Assert.Equal("Raspberry Pi · 1920 × 1080", check.GetProperty("detail").GetString());
        Assert.Contains("Raspberry Pi · player 1.0.12", screens, StringComparison.Ordinal);
    }
}
