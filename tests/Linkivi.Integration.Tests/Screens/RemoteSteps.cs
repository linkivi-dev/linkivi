using System.Net.Http.Json;
using System.Text.Json;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations.Contracts;
using Linkivi.Screens.Player;
using Linkivi.Screens.Remote;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OfferLimitSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>Someone drives screens from a distance, and the devices answer (ecrans.md, rules 52 to 61).</summary>
internal static class RemoteSteps
{
    /// <summary>A company whose offer has it; the accounts of the tests start in Essential.</summary>
    public static async Task<Guid> ProAsync(AccountsHost host, string owner, string name)
    {
        var organization = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(owner, name));
        await OnPlanAsync(host, organization, Plan.Pro);
        return organization;
    }

    /// <summary>One of the buttons of the menus and of the « À distance » tab.</summary>
    public static Task<HttpResponseMessage> DoAsync(HttpClient client, RemoteAction action, Guid target, bool zone = false, params (string Key, string Value)[] more) =>
        PostAsync(client, "/screens", "screen-remote", [("Do", $"{action}:{(zone ? "zone" : "screen")}:{target}"), .. more]);

    /// <summary>An action nobody received for two minutes.</summary>
    public static Task AgeAsync(AccountsHost host, Guid organization) =>
        InScreensAsync(host, organization, db => db.Commands.ExecuteUpdateAsync(
            set => set.SetProperty(c => c.AskedAt, c => c.AskedAt.AddMinutes(-2)), TestContext.Current.CancellationToken));

    public static Task<List<ScreenCommand>> CommandsAsync(AccountsHost host, Guid organization) =>
        InScreensAsync(host, organization, db => db.Commands.AsNoTracking().OrderBy(c => c.AskedAt).ToListAsync(TestContext.Current.CancellationToken));

    public static Task<HttpResponseMessage> ReceiveAsync(HttpClient device, Guid command) =>
        device.PostAsync(Api($"commands/{command}/receipt"), null, TestContext.Current.CancellationToken);

    public static Task<HttpResponseMessage> ProgressAsync(HttpClient device, Guid command, int percent) =>
        device.PostAsJsonAsync(Api($"commands/{command}/progress"), new PlayerRefresh(percent), TestContext.Current.CancellationToken);

    public static Uri Api(string path) => new($"/api/player/v1/{path}", UriKind.Relative);

    /// <summary>The device says what it is: an app gives images, a browser does not.</summary>
    public static Task<HttpResponseMessage> AliveAsync(HttpClient device, string type = "android") =>
        device.PostAsJsonAsync(Api("heartbeat"), new PlayerHeartbeat(type, "1.0", null), TestContext.Current.CancellationToken);

    /// <summary>The stream of the device, past its first revision.</summary>
    public static async Task<StreamReader> ListenAsync(HttpClient device)
    {
        var stream = await device.GetAsync(Api("events"), HttpCompletionOption.ResponseHeadersRead, TestContext.Current.CancellationToken);
        return new StreamReader(await stream.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>The next order of the stream.</summary>
    public static async Task<(Guid Id, string Action)> OrderAsync(StreamReader stream)
    {
        while (await stream.ReadLineAsync(TestContext.Current.CancellationToken) is { } line)
        {
            if (line == "event: command")
            {
                var data = JsonDocument.Parse((await stream.ReadLineAsync(TestContext.Current.CancellationToken))!["data: ".Length..]).RootElement;
                return (data.GetProperty("id").GetGuid(), data.GetProperty("action").GetString()!);
            }
        }

        throw new InvalidOperationException("The stream ended without an order.");
    }

    public static async Task<HttpResponseMessage> ShotAsync(HttpClient client, Guid screen)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri($"/screens/{screen}/shot", UriKind.Relative));
        request.Headers.Add("RequestVerificationToken", await AccountsHost.FormTokenAsync(client, "/screens"));
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    public static ByteArrayContent Jpeg(params byte[] rest)
    {
        var content = new ByteArrayContent([0xFF, 0xD8, 0xFF, .. rest]);
        content.Headers.ContentType = new("image/jpeg");
        return content;
    }
}
