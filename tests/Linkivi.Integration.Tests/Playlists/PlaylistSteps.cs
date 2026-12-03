using System.Globalization;
using System.Net.Http.Headers;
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

    /// <summary>
    /// Each image chosen alone in the add window, one after the other (applications.md, rule 1); the first with
    /// <paramref name="version"/>, the next ones with the version shown then. Returns the last response.
    /// </summary>
    public static async Task<HttpResponseMessage> AddAsync(HttpClient client, Guid playlist, string version, params Guid[] media)
    {
        var path = $"/playlists/{playlist}?add=image";
        if (media.Length == 0)
        {
            return await PostAsync(client, path, "add-images", ("Input.Version", version));
        }

        HttpResponseMessage? response = null;
        foreach (var (one, index) in media.Select((m, i) => (m, i)))
        {
            response?.Dispose();
            response = await PostAsync(client, path, "add-images", ("Input.Version", index == 0 ? version : await ShownVersionAsync(client, playlist)), ("MediaId", one.ToString()));
        }

        return response!;
    }

    /// <summary>The add window opened at position <paramref name="at"/> (from 1), one image chosen.</summary>
    public static Task<HttpResponseMessage> AddAtAsync(HttpClient client, Guid playlist, string version, int at, Guid media) =>
        PostAsync(client, $"/playlists/{playlist}?add=image&at={at}", "add-images", ("Input.Version", version), ("MediaId", media.ToString()));

    /// <summary>The media of a content changed from its window (rule 10).</summary>
    public static Task<HttpResponseMessage> ChangeMediaAsync(HttpClient client, Guid playlist, Guid content, string version, Guid media) =>
        PostAsync(client, $"/playlists/{playlist}?content={content}&change=true", "add-images", ("Input.Version", version), ("MediaId", media.ToString()));

    /// <summary>The version the page shows now, as a form would post it.</summary>
    public static async Task<string> ShownVersionAsync(HttpClient client, Guid playlist)
    {
        var html = await client.GetStringAsync(new Uri($"/playlists/{playlist}?add=image", UriKind.Relative), TestContext.Current.CancellationToken);
        var start = html.IndexOf("name=\"Input.Version\" value=\"", StringComparison.Ordinal) + "name=\"Input.Version\" value=\"".Length;
        return html[start..html.IndexOf('"', start)];
    }

    /// <summary>Files imported from the add window opened with this search; the response is the window shown after it.</summary>
    public static async Task<HttpResponseMessage> ImportInPickerAsync(HttpClient client, string search, Guid playlist, params (string Name, byte[] Content)[] files)
    {
        var path = $"/playlists/{playlist}?add=image&q={Uri.EscapeDataString(search)}";
        var token = await AccountsHost.FormTokenAsync(client, path);
        using var form = new MultipartFormDataContent
        {
            { new StringContent("picker-import"), "_handler" },
            { new StringContent(token), "__RequestVerificationToken" },
        };
        foreach (var (name, content) in files)
        {
            var file = new ByteArrayContent(content);
            file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(file, "files", name);
        }

        return await client.PostAsync(new Uri(path, UriKind.Relative), form, TestContext.Current.CancellationToken);
    }

    /// <summary>A content dragged to <paramref name="position"/> (from 0) with its handle.</summary>
    public static Task<HttpResponseMessage> MoveAsync(HttpClient client, Guid playlist, Guid content, string version, int position) =>
        PostAsync(client, $"/playlists/{playlist}", $"content-{content}", ("Input.Version", version), ("act", "move"), ("position", position.ToString(CultureInfo.InvariantCulture)));

    /// <summary>The duration changed in the row of the content, without opening its window.</summary>
    public static Task<HttpResponseMessage> RowDurationAsync(HttpClient client, Guid playlist, Guid content, string version, string duration) =>
        PostAsync(client, $"/playlists/{playlist}", $"content-{content}", ("Input.Version", version), ("act", "duration"), ("Duration", duration));

    public static Task<HttpResponseMessage> ActAsync(HttpClient client, Guid playlist, Guid content, string version, string act) =>
        PostAsync(client, $"/playlists/{playlist}", $"content-{content}", ("Input.Version", version), ("act", act));

    /// <summary>The duration of an image as typed in the field: « 1:30 » or « 90 »; the other settings at their defaults.</summary>
    public static Task<HttpResponseMessage> DurationAsync(HttpClient client, Guid playlist, Guid content, string version, string duration) =>
        SettingsAsync(client, playlist, content, version, ("Duration", duration));

    /// <summary>« Enregistrer » in the window of a content, with these fields.</summary>
    public static Task<HttpResponseMessage> SettingsAsync(HttpClient client, Guid playlist, Guid content, string version, params (string Key, string Value)[] fields) =>
        PostAsync(client, $"/playlists/{playlist}?content={content}", "content-settings", [("Input.Version", version), ("act", "save"), .. fields]);

    /// <summary>What « Publier » of the Screens page does to a playlist: its draft becomes what screens show.</summary>
    public static async Task PublishAsync(AccountsHost host, Guid organization, Guid playlist)
    {
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(organization);
        await scope.ServiceProvider.GetRequiredService<IPlaylistPublisher>().PublishAsync([playlist], TestContext.Current.CancellationToken);
    }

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

    public void Show(Guid playlist, string name, Guid zone, bool portrait = false, PlaylistScreenState state = PlaylistScreenState.Online) =>
        (shown.TryGetValue(playlist, out var screens) ? screens : shown[playlist] = [])
        .Add(new PlaylistScreen(Guid.NewGuid(), name, zone, portrait) { State = state });

    public Task<IReadOnlyList<PlaylistShowing>> ShowingsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PlaylistShowing>>(shown.SelectMany(p => p.Value.Select(s => new PlaylistShowing(p.Key, s))).ToList());

    public Task<IReadOnlyList<PlaylistScreen>> ScreensAsync(Guid playlistId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PlaylistScreen>>(shown.TryGetValue(playlistId, out var screens) ? screens : []);
}
