using System.IO.Compression;
using System.Net.Http.Json;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Screens.Player;
using Linkivi.Screens.Updates;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.RemoteSteps;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>Someone updates players, and the devices answer (ecrans.md, rules 62 to 68).</summary>
internal static class UpdateSteps
{
    public const string Old = "1.0.457";
    public const string New = "1.0.478";

    /// <summary>A server on which both players were put, in a later version than the devices.</summary>
    public static async Task<AccountsHost> HostAsync(PostgresFixture postgres, string android = New, string raspberry = New)
    {
        var folder = Directory.CreateTempSubdirectory("linkivi-players").FullName;
        await File.WriteAllTextAsync(Path.Combine(folder, $"linkivi-player_{raspberry}_all.deb"), "paquet", TestContext.Current.CancellationToken);
        var apk = Path.Combine(folder, "linkivi.apk");
        await using (var zip = new ZipArchive(File.Create(apk), ZipArchiveMode.Create))
        {
            await using var version = new StreamWriter(zip.CreateEntry("assets/version.txt").Open());
            await version.WriteAsync(android);
        }

        return new AccountsHost(await postgres.CreateDatabaseAsync(), ("Android:Apk", apk), ("RaspberryPi:Folder", folder));
    }

    public static Task<HttpResponseMessage> BeatAsync(HttpClient device, string type, string? version, string? update = "auto", string? system = null) =>
        device.PostAsJsonAsync(Api("heartbeat"), new PlayerHeartbeat(type, version, null, system, update), TestContext.Current.CancellationToken);

    /// <summary>A Raspberry Pi late by one version, online.</summary>
    public static async Task<(Guid Screen, HttpClient Device)> LatePiAsync(AccountsHost host, HttpClient client, string name, Guid zone)
    {
        var (screen, token) = await PairAsync(host, client, name, zone);
        var device = Device(host, token);
        await BeatAsync(device, "raspberry", Old);
        return (screen, device);
    }

    public static async Task<(Guid Screen, HttpClient Device)> LateAndroidAsync(AccountsHost host, HttpClient client, string name, Guid zone, string? update, string? system)
    {
        var (screen, token) = await PairAsync(host, client, name, zone);
        var device = Device(host, token);
        await BeatAsync(device, "androidtv", Old, update, system);
        return (screen, device);
    }

    public static Task<HttpResponseMessage> UpdateAsync(HttpClient client, Guid screen, bool confirmed = false) =>
        PostAsync(client, "/settings/updates", "player-update", [("Do", screen.ToString()), .. confirmed ? new[] { ("Confirmed", "true") } : []]);

    public static Task<HttpResponseMessage> UpdateAllAsync(HttpClient client, params Guid[] ticked) =>
        PostAsync(client, "/settings/updates", "player-update", [("Do", "all"), .. ticked.Select(t => ("Pick", t.ToString()))]);

    public static async Task<PlayerUpdate> UpdateOfAsync(AccountsHost host, Guid organization, Guid screen) =>
        await InScreensAsync(host, organization, db => db.Updates.AsNoTracking().SingleAsync(u => u.ScreenId == screen, TestContext.Current.CancellationToken));

    /// <summary>The device takes the order of its update; returns its id.</summary>
    public static async Task<Guid> TakeAsync(AccountsHost host, Guid organization, Guid screen, HttpClient device)
    {
        var order = (await UpdateOfAsync(host, organization, screen)).CommandId ?? throw new InvalidOperationException("Its turn has not come.");
        (await ReceiveAsync(device, order)).EnsureSuccessStatusCode();
        return order;
    }

    public static Task<HttpResponseMessage> TellAsync(HttpClient device, Guid order, string state, int percent = 0, string? reason = null) =>
        device.PostAsJsonAsync(Api($"updates/{order}"), new PlayerUpdateNews(state, percent, reason), TestContext.Current.CancellationToken);

    /// <summary>The turn of the service that makes the updates go on.</summary>
    public static async Task TurnAsync(AccountsHost host)
    {
        await using var scope = host.Request();
        await scope.ServiceProvider.GetRequiredService<PlayerUpdater>().RunAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>No news of the updates for this long, then the turn of the service.</summary>
    public static async Task SilenceAsync(AccountsHost host, Guid organization, TimeSpan silence)
    {
        await InScreensAsync(host, organization, db => db.Updates.ExecuteUpdateAsync(
            set => set.SetProperty(u => u.ChangedAt, u => u.ChangedAt - silence), TestContext.Current.CancellationToken));
        await TurnAsync(host);
    }

    /// <summary>What the line of a player says, « Failed » for example.</summary>
    public static string LineOf(string page, Guid screen)
    {
        var at = page.IndexOf($"data-player=\"{screen}\" data-line=\"", StringComparison.Ordinal);
        return at < 0 ? "" : page[(at + $"data-player=\"{screen}\" data-line=\"".Length)..].Split('"')[0];
    }
}
