using System.Globalization;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Modularity;
using Linkivi.Playlists;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Media.MediaSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>Playlists made through their pages, read back from the playlists schema.</summary>
internal static class PlaylistSteps
{
    /// <summary>Creates the playlist through « Nouvelle liste »; returns its id.</summary>
    public static async Task<Guid> CreateAsync(HttpClient client, string name)
    {
        var response = await PostAsync(client, "/playlists?new=true", "new-playlist", ("Input.Name", name));
        var location = response.Headers.Location?.PathAndQuery ?? throw new InvalidOperationException($"No playlist created: {response.StatusCode}.");
        return Guid.Parse(location["/playlists/".Length..], CultureInfo.InvariantCulture);
    }

    /// <summary>Imports these images and returns their ids, in the order of the names.</summary>
    public static async Task<Guid[]> ImagesAsync(AccountsHost host, HttpClient client, Guid organization, params string[] names)
    {
        await ImportAsync(client, names.Select(n => (n + ".png", Png(16, 10))).ToArray());
        var items = await InMediaAsync(host, organization, db => db.Items.ToListAsync(TestContext.Current.CancellationToken));
        return names.Select(n => items.Single(i => i.Name == n).Id).ToArray();
    }

    public static Task<HttpResponseMessage> AddAsync(HttpClient client, Guid playlist, string version, params Guid[] media) =>
        PostAsync(client, $"/playlists/{playlist}?add=true", "add-images", [("Input.Version", version), .. media.Select(m => ("MediaIds", m.ToString()))]);

    public static Task<HttpResponseMessage> ActAsync(HttpClient client, Guid playlist, Guid content, string version, string act) =>
        PostAsync(client, $"/playlists/{playlist}", $"content-{content}", ("Input.Version", version), ("act", act));

    /// <summary>The duration as typed in the field: « 1:30 » or « 90 ».</summary>
    public static Task<HttpResponseMessage> DurationAsync(HttpClient client, Guid playlist, Guid content, string version, string duration) =>
        PostAsync(client, $"/playlists/{playlist}?content={content}", "content-settings", ("Input.Version", version), ("Input.Duration", duration), ("act", "save"));

    public static Task<HttpResponseMessage> PublishAsync(HttpClient client, Guid playlist, string version) =>
        PostAsync(client, $"/playlists/{playlist}", "publish", ("Input.Version", version));

    public static async Task<Playlist> PlaylistAsync(AccountsHost host, Guid organization, Guid id) =>
        await InPlaylistsAsync(host, organization, db => db.Playlists.SingleAsync(p => p.Id == id, TestContext.Current.CancellationToken));

    public static async Task<string> VersionAsync(AccountsHost host, Guid organization, Guid id) =>
        (await PlaylistAsync(host, organization, id)).Version.ToString(CultureInfo.InvariantCulture);

    public static Task<List<PlaylistItem>> ItemsAsync(AccountsHost host, Guid organization, Guid id) =>
        InPlaylistsAsync(host, organization, db => db.Items.Where(i => i.PlaylistId == id).OrderBy(i => i.Position).ToListAsync(TestContext.Current.CancellationToken));

    public static async Task<T> InPlaylistsAsync<T>(AccountsHost host, Guid organization, Func<PlaylistsDbContext, Task<T>> work)
    {
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(organization);
        return await work(scope.ServiceProvider.GetRequiredService<PlaylistsDbContext>());
    }

    public static Guid MediaOf(PlaylistItem item) => Applications.MediaOf(item.Application, item.Settings) ?? Guid.Empty;
}

/// <summary>Screens a test says show a playlist, without pairing devices.</summary>
internal sealed class FakeScreens : IPlaylistUsage
{
    private readonly Dictionary<Guid, List<PlaylistScreen>> shown = [];

    public void Show(Guid playlist, string name, Guid zone) =>
        (shown.TryGetValue(playlist, out var screens) ? screens : shown[playlist] = []).Add(new PlaylistScreen(Guid.NewGuid(), name, zone));

    public Task<IReadOnlyList<PlaylistScreen>> ScreensAsync(Guid playlistId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PlaylistScreen>>(shown.TryGetValue(playlistId, out var screens) ? screens : []);
}
