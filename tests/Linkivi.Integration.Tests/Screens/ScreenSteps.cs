using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Modularity;
using Linkivi.Screens;
using Linkivi.Screens.Player;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>A device asking for codes, and people connecting screens through the Screens page.</summary>
internal static class ScreenSteps
{
    public static async Task<PairingCode> RequestCodeAsync(AccountsHost host)
    {
        var response = await host.CreateClient().PostAsync(new Uri("/api/player/v1/pairing", UriKind.Relative), null, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<PairingCode>(TestContext.Current.CancellationToken))!;
    }

    /// <summary>A client of the device, with its token.</summary>
    public static HttpClient Device(AccountsHost host, string token)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public static Task<HttpResponseMessage> ConnectAsync(HttpClient client, string code, string name, Guid zone, Guid? playlist = null) =>
        PostAsync(client, "/screens?connect=true", "connect-screen",
            ("Input.Code", code), ("Input.Name", name), ("Input.ZoneId", zone.ToString()), ("Input.PlaylistId", playlist?.ToString() ?? ""));

    /// <summary>A device asks for a code and someone types it; returns the screen and its token.</summary>
    public static async Task<(Guid Screen, string Token)> PairAsync(AccountsHost host, HttpClient client, string name, Guid zone, Guid? playlist = null)
    {
        var code = await RequestCodeAsync(host);
        var response = await ConnectAsync(client, code.Code, name, zone, playlist);
        var location = response.Headers.Location?.PathAndQuery ?? throw new InvalidOperationException($"No screen connected: {response.StatusCode}.");
        return (Guid.Parse(location[(location.IndexOf("connected=", StringComparison.Ordinal) + 10)..], CultureInfo.InvariantCulture), code.Secret);
    }

    public static Task<HttpResponseMessage> SaveAsync(
        HttpClient client, Guid screen, string version, string name, Guid zone, Guid? playlist, params (string Key, string Value)[] format) =>
        PostAsync(client, $"/screens?open={screen}", "screen-settings",
            [("Input.Version", version), ("Input.Name", name), ("Input.ZoneId", zone.ToString()), ("Input.PlaylistId", playlist?.ToString() ?? ""), .. format]);

    /// <summary>The orange « Publier » of the Screens page.</summary>
    public static Task<HttpResponseMessage> PublishScreensAsync(HttpClient client) =>
        PostAsync(client, "/screens", "publish-screens");

    public static Task<HttpResponseMessage> DeleteAsync(HttpClient client, Guid screen) =>
        PostAsync(client, $"/screens?delete={screen}", "delete-screen");

    public static async Task<PlayerState> StateAsync(HttpClient device) =>
        (await device.GetFromJsonAsync<PlayerState>(new Uri("/api/player/v1/state", UriKind.Relative), TestContext.Current.CancellationToken))!;

    public static Task<HttpResponseMessage> HeartbeatAsync(HttpClient device, string? revision) =>
        device.PostAsJsonAsync(new Uri("/api/player/v1/heartbeat", UriKind.Relative), new PlayerHeartbeat("web", "1.0", revision), TestContext.Current.CancellationToken);

    public static async Task<string> ScreenVersionAsync(AccountsHost host, Guid organization, Guid screen) =>
        (await InScreensAsync(host, organization, db => db.Screens.SingleAsync(s => s.Id == screen, TestContext.Current.CancellationToken)))
            .Version.ToString(CultureInfo.InvariantCulture);

    public static async Task<T> InScreensAsync<T>(AccountsHost host, Guid organization, Func<ScreensDbContext, Task<T>> work)
    {
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(organization);
        return await work(scope.ServiceProvider.GetRequiredService<ScreensDbContext>());
    }

    /// <summary>A playlist with these images, published.</summary>
    public static async Task<(Guid Playlist, Guid[] Images)> PublishedPlaylistAsync(AccountsHost host, HttpClient client, Guid organization, string name, params string[] images)
    {
        var media = await ImagesAsync(host, client, organization, images);
        var playlist = await CreateAsync(client, name);
        await AddAsync(client, playlist, await VersionAsync(host, organization, playlist), media);
        await PublishAsync(host, organization, playlist);
        return (playlist, media);
    }
}
