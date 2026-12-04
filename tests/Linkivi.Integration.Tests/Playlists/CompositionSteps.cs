using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Playlists;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>What the composition tests do again and again: a page, a save of the composer, the library read back.</summary>
internal static class CompositionSteps
{
    public static string Page(Guid? image = null, string title = "Bienvenue chez Horizon SA", int w = 1920, int h = 1080) => $$"""
        {"v":1,"w":{{w}},"h":{{h}},"bg":"#0B1F3A","els":[
          {"id":"e1","type":"text","x":115,"y":350,"w":840,"h":110,"rot":0,"opacity":1,"text":"{{title}}","size":96,"weight":700,"color":"#FFFFFF"},
          {"id":"e2","type":"image","x":1040,"y":108,"w":768,"h":864,"rot":0,"opacity":1,"media":{{(image is { } id ? $"\"{id}\"" : "null")}}},
          {"id":"e3","type":"qr","x":115,"y":760,"w":170,"h":170,"rot":0,"opacity":1,"url":"https://horizon-sa.test/plan"}]}
        """;

    /// <summary>A save of the composer: « new » or the composition, with the version it opened.</summary>
    public static Task<HttpResponseMessage> SaveAsync(
        HttpClient client, string target, uint version, string name, string page, Guid? playlist = null, int? at = null) =>
        PutAsync(client, "/compositions/new", $"/compositions/{target}", new { version, name, doc = JsonNode.Parse(page), playlistId = playlist, at });

    /// <summary>A new composition, saved once: its id and version.</summary>
    public static async Task<(Guid Id, uint Version)> CreatedAsync(HttpClient client, string name, string page, Guid? playlist = null, int? at = null)
    {
        var response = await SaveAsync(client, "new", 0, name, page, playlist, at);
        response.EnsureSuccessStatusCode();
        var saved = await response.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken);
        return (Guid.Parse(saved!["id"]!.GetValue<string>(), CultureInfo.InvariantCulture), saved["version"]!.GetValue<uint>());
    }

    /// <summary>A PUT of the composer, with the token of the page it was opened from.</summary>
    public static async Task<HttpResponseMessage> PutAsync(HttpClient client, string from, string path, object body)
    {
        var token = await AccountsHost.FormTokenAsync(client, from);
        using var request = new HttpRequestMessage(HttpMethod.Put, new Uri(path, UriKind.Relative))
        {
            Content = new StringContent(JsonSerializer.Serialize(body), System.Text.Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("RequestVerificationToken", token);
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    public static Task<List<Linkivi.Playlists.Compositions.SavedComposition>> LibraryAsync(AccountsHost host, Guid organization) =>
        PlaylistSteps.InPlaylistsAsync(host, organization, db => db.Library.OrderBy(c => c.CreatedAt).ToListAsync(TestContext.Current.CancellationToken));

    /// <summary>The composition a content of a list points to.</summary>
    public static Guid? CompositionOf(PlaylistItem item) => Applications.CompositionOf(item.Application, item.Settings);
}
