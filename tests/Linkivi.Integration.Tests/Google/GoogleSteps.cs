using System.Net;
using System.Text.RegularExpressions;
using Linkivi.Google;
using Linkivi.Google.Contracts;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Modularity;
using Linkivi.Playlists;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;

namespace Linkivi.Integration.Tests.Google;

/// <summary>Google Slides installed and the company's account connected through the fake Google; presentations chosen, added and copied.</summary>
internal static class GoogleSteps
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>A host where the server's configuration plugs Google (administration.md, rule 16): its applications are unlocked.</summary>
    public static AccountsHost GoogleHost(string connectionString) =>
        new(connectionString, ("Google:ClientId", "4242-fake.apps.googleusercontent.com"), ("Google:ClientSecret", "fake-google-secret"));

    /// <summary>Where a redirect goes, as a path: the pages give an absolute address, the endpoints a relative one.</summary>
    public static string Where(HttpResponseMessage response) =>
        response.Headers.Location is { IsAbsoluteUri: true } absolute ? absolute.PathAndQuery : response.Headers.Location?.OriginalString ?? "";

    public static Task<HttpResponseMessage> InstallAsync(HttpClient client, string app = "google-slides") =>
        PostAsync(client, $"/settings/apps?add=true&app={app switch { "google-sheets" => "GoogleSheets", "google-docs" => "GoogleDocs", "google-drive" => "GoogleDrive", _ => "GoogleSlides" }}", "install-app", ("app", app));

    /// <summary>« Continuer avec Google » up to the fake Google page: the address of « Autoriser » (« allow »), of the box left empty (« untick ») or of « Refuser » (« refuse »).</summary>
    public static async Task<string> StartAsync(HttpClient client, string answer = "allow")
    {
        using var connect = await client.GetAsync(new Uri(IGoogleAccount.ConnectPath, UriKind.Relative), Ct);
        Assert.Equal(HttpStatusCode.Redirect, connect.StatusCode);
        var page = await PageAsync(client, connect.Headers.Location!.OriginalString);
        return WebUtility.HtmlDecode(Regex.Match(page, $"id=\"fake-{answer}\" href=\"([^\"]+)\"").Groups[1].Value);
    }

    public static async Task<HttpResponseMessage> ConnectAsync(HttpClient client, string answer = "allow") =>
        await client.GetAsync(new Uri(await StartAsync(client, answer), UriKind.Relative), Ct);

    /// <summary>Google Slides installed, its account connected by <paramref name="client"/>, an owner or an administrator, and these files picked in Google's window.</summary>
    public static async Task ReadyAsync(HttpClient client, Guid playlist, params string[] files)
    {
        using var installed = await InstallAsync(client);
        using var connected = await ConnectAsync(client);
        Assert.Equal("/settings/apps?google=connected", Where(connected));
        using var picked = await PickAsync(client, playlist, files);
        Assert.Equal(HttpStatusCode.Redirect, picked.StatusCode);
    }

    /// <summary>The files Google's window gives back to the add window of the list.</summary>
    public static Task<HttpResponseMessage> PickAsync(HttpClient client, Guid playlist, params string[] files) =>
        PickForAsync(client, "google-slides", playlist, files);

    public static Task<HttpResponseMessage> PickForAsync(HttpClient client, string app, Guid playlist, params string[] files) =>
        PostAsync(client, $"/playlists/{playlist}?add={app}", "google-picked", ("FileIds", string.Join(',', files)));

    /// <summary>« Ajouter à la liste » in the add window of the list.</summary>
    public static Task<HttpResponseMessage> AddAsync(HttpClient client, Guid playlist, string version, string file, string query = "", string app = "google-slides") =>
        PostAsync(client, $"/playlists/{playlist}?add={app}{query}", "add-google", ("Input.Version", version), ("FileId", file));

    /// <summary>The window of a Google Slides content, posted with « Enregistrer » unless <paramref name="fields"/> name another act.</summary>
    public static Task<HttpResponseMessage> WindowAsync(HttpClient client, Guid playlist, Guid content, string version, params (string Key, string Value)[] fields) =>
        PostAsync(client, $"/playlists/{playlist}?content={content}", "google-content",
            [("Input.Version", version), .. fields.Any(f => f.Key == "act") ? fields : [("act", "save"), .. fields]]);

    /// <summary>The copies of the company, once none waits or runs any more (15 seconds at most).</summary>
    public static async Task<List<GoogleCopy>> FinishedAsync(AccountsHost host, Guid organization)
    {
        for (var tries = 0; ; tries++)
        {
            var copies = await InGoogleAsync(host, organization, db => db.Copies.AsNoTracking().OrderBy(e => e.RequestedAt).ToListAsync(Ct));
            if (copies.All(e => e.State is GoogleCopyState.Done or GoogleCopyState.Failed) || tries > 150)
            {
                return copies;
            }

            await Task.Delay(100, Ct);
        }
    }

    /// <summary>The settings of the only content of the list.</summary>
    public static async Task<(Guid Id, GoogleSlidesSettings Settings)> ContentAsync(AccountsHost host, Guid organization, Guid playlist)
    {
        var item = Assert.Single(await ItemsAsync(host, organization, playlist));
        return (item.Id, Applications.ReadGoogleSlides(item.Application, item.Settings)!);
    }

    /// <summary>Forgets when the files were read, as 10 minutes later, then runs « Mise à jour automatique » once.</summary>
    public static async Task<int> FollowAsync(AccountsHost host, Guid organization)
    {
        await LaterAsync(host, organization);
        return await host.Service<GoogleAutoUpdater>().RunAsync(Ct);
    }

    public static Task LaterAsync(AccountsHost host, Guid organization) =>
        InGoogleAsync(host, organization, db => db.Files.ExecuteUpdateAsync(s => s.SetProperty(f => f.CheckedAt, DateTimeOffset.UnixEpoch), Ct));

    public static async Task<T> InGoogleAsync<T>(AccountsHost host, Guid organization, Func<GoogleDbContext, Task<T>> work)
    {
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(organization);
        return await work(scope.ServiceProvider.GetRequiredService<GoogleDbContext>());
    }
}
