using System.IO.Compression;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Playlists.HtmlPages;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>What the page editor and its import do, through the same calls (applications.md, rules 139 to 150).</summary>
internal static class HtmlPageSteps
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static Task<HttpResponseMessage> InstallAsync(HttpClient client) =>
        PostAsync(client, "/settings/apps?add=true&app=HtmlPage", "install-app", ("app", "html-page"));

    public static async Task<HttpResponseMessage> PutAsync(
        HttpClient client, string target, string name, string html, uint version = 0, Guid? playlist = null, params (string Path, byte[]? Data)[] files)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, new Uri($"/media/pages/{target}", UriKind.Relative));
        request.Headers.Add("RequestVerificationToken", await AccountsHost.FormTokenAsync(client, "/playlists?new=true"));
        request.Content = JsonContent.Create(
            new HtmlPageSave(version, name, html, "h1{color:red}", "", files.ToDictionary(f => f.Path, f => new HtmlFile("text/html", f.Data is null ? null : Convert.ToBase64String(f.Data))), "<h1>Figée</h1>", playlist, null),
            options: new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return await client.SendAsync(request, Ct);
    }

    /// <summary>The page saved, with its version.</summary>
    public static async Task<(Guid Id, uint Version)> SavedAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await TextAsync(response));
        var saved = await JsonAsync(response);
        return (saved.GetProperty("id").GetGuid(), saved.GetProperty("version").GetUInt32());
    }

    public static async Task<HttpResponseMessage> ImportAsync(HttpClient client, string name, byte[] content)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/media/pages/import", UriKind.Relative));
        request.Headers.Add("RequestVerificationToken", await AccountsHost.FormTokenAsync(client, "/playlists?new=true"));
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        request.Content = new MultipartFormDataContent { { file, "file", name } };
        return await client.SendAsync(request, Ct);
    }

    public static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement;

    public static async Task<string> RefusalAsync(HttpResponseMessage response)
    {
        Assert.False(response.IsSuccessStatusCode);
        return (await JsonAsync(response)).GetProperty("text").GetString()!;
    }

    public static byte[] Zip(params (string Name, string Content)[] files) => Zip(files.Select(f => (f.Name, Encoding.UTF8.GetBytes(f.Content))).ToArray());

    public static byte[] Zip(params (string Name, byte[] Content)[] files)
    {
        using var content = new MemoryStream();
        using (var zip = new ZipArchive(content, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, bytes) in files)
            {
                using var entry = zip.CreateEntry(name).Open();
                entry.Write(bytes);
            }
        }

        return content.ToArray();
    }
}
