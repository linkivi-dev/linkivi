using System.Net;
using Linkivi.Canva;
using Linkivi.Canva.Contracts;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Canva;

/// <summary>Canva installed and its account connected through the fake Canva; designs added to a list and their exports followed.</summary>
internal static class CanvaSteps
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static Task<HttpResponseMessage> InstallAsync(HttpClient client) =>
        PostAsync(client, "/settings/apps?add=true&app=Canva", "install-app", ("app", "canva"));

    /// <summary>« Se connecter à Canva », then « Autoriser » on the fake Canva page.</summary>
    public static async Task ConnectAsync(HttpClient client)
    {
        using var connect = await client.GetAsync(new Uri("/canva/connect", UriKind.Relative), Token);
        Assert.Equal(HttpStatusCode.Redirect, connect.StatusCode);
        var page = await PageAsync(client, connect.Headers.Location!.OriginalString);
        var link = System.Text.RegularExpressions.Regex.Match(page, "id=\"fake-allow\" href=\"([^\"]+)\"").Groups[1].Value;
        using var back = await client.GetAsync(new Uri(System.Net.WebUtility.HtmlDecode(link), UriKind.Relative), Token);
        Assert.Contains("canva=connected", back.Headers.Location?.OriginalString, StringComparison.Ordinal);
    }

    /// <summary>Canva installed and its account connected by <paramref name="client"/>, an owner or an administrator.</summary>
    public static async Task ReadyAsync(HttpClient client)
    {
        using var _ = await InstallAsync(client);
        await ConnectAsync(client);
    }

    /// <summary>« Ajouter ce design » in the add window of the list, « Type de contenu » set to <paramref name="mode"/> (rule 99).</summary>
    public static Task<HttpResponseMessage> AddDesignAsync(HttpClient client, Guid playlist, string version, string design, string query = "", string mode = "still") =>
        PostAsync(client, $"/playlists/{playlist}?add=canva{query}", "add-canva", ("Input.Version", version), ("DesignId", design), ("Mode", mode));

    /// <summary>The window of a Canva content, posted with « Enregistrer » unless <paramref name="fields"/> name another act.</summary>
    public static Task<HttpResponseMessage> WindowAsync(HttpClient client, Guid playlist, Guid content, string version, params (string Key, string Value)[] fields) =>
        PostAsync(client, $"/playlists/{playlist}?content={content}", "canva-content",
            [("Input.Version", version), .. fields.Any(f => f.Key == "act") ? fields : [("act", "save"), .. fields]]);

    /// <summary>The exports of the company, once none waits or runs any more (10 seconds at most).</summary>
    public static async Task<List<CanvaExport>> FinishedAsync(AccountsHost host, Guid organization)
    {
        for (var tries = 0; ; tries++)
        {
            var exports = await InCanvaAsync(host, organization, db => db.Exports.AsNoTracking().OrderBy(e => e.RequestedAt).ToListAsync(Token));
            if (exports.All(e => e.State is CanvaExportState.Done or CanvaExportState.Failed) || tries > 100)
            {
                return exports;
            }

            await Task.Delay(100, Token);
        }
    }

    public static async Task<T> InCanvaAsync<T>(AccountsHost host, Guid organization, Func<CanvaDbContext, Task<T>> work)
    {
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(organization);
        return await work(scope.ServiceProvider.GetRequiredService<CanvaDbContext>());
    }
}
