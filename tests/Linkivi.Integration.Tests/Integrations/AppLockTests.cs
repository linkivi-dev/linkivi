using Linkivi.Canva;
using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Integrations.IntegrationSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Integrations;

/// <summary>
/// An application locked while its provider is not plugged in the console (applications.md, rule 98; administration.md, rule 14): Canva in
/// the Store, Réglages › Applications and the column of the playlists. Nothing is erased; everything comes back.
/// </summary>
public class AppLockTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Unplugged_Canva_cannot_be_installed_nor_connected()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);

        var store = await PageAsync(owner, "/settings/apps?add=true&cat=GroupDocuments&app=Canva");
        using var install = await InstallAsync(owner);
        var settings = await PageAsync(owner, "/settings/apps");
        using var connect = await owner.GetAsync(new Uri("/canva/connect", UriKind.Relative), Token);

        Assert.Contains("Pas encore disponible", store, StringComparison.Ordinal);
        Assert.Contains("Bientôt proposée sur votre espace", store, StringComparison.Ordinal);
        Assert.DoesNotContain("value=\"canva\"", store, StringComparison.Ordinal);
        Assert.DoesNotContain("data-app-row=\"canva\"", settings, StringComparison.Ordinal);
        Assert.Equal("/settings/apps", Where(connect));
    }

    [Fact]
    public async Task Unplugging_Canva_locks_it_where_installed_keeps_the_account_and_plugging_again_brings_it_back()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var team = await host.SignedInClientAsync(Team);
        var owner = await host.SignedInClientAsync(Owner);
        using var _ = await PlugAsync(team, "canva", "save", ("ClientId", "OC-abc"), ("Secret", "cnvca-secret"));
        using var installed = await InstallAsync(owner);
        await ConnectAsync(owner);
        var playlist = await Playlists.PlaylistSteps.CreateAsync(owner, "Accueil");

        var confirm = await PageAsync(team, $"{Page}?unplug=canva");
        using var __ = await PostAsync(team, $"{Page}?unplug=canva", "unplug");
        var settings = await PageAsync(owner, "/settings/apps");
        var store = await PageAsync(owner, "/settings/apps?add=true&app=Canva");
        var column = await PageAsync(owner, $"/playlists/{playlist}");
        using var connect = await owner.GetAsync(new Uri("/canva/connect", UriKind.Relative), Token);
        using var off = await PostAsync(owner, "/settings/apps", "apps", ("app", "canva:off"));
        using var disconnect = await PostAsync(owner, "/settings/apps?disconnect=canva", "canva-disconnect");
        var account = await AccountAsync(host, horizon);
        using var ___ = await PlugAsync(team, "canva", "save", ("ClientId", "OC-abc"), ("Secret", "cnvca-secret"));
        var back = await PageAsync(owner, "/settings/apps");

        Assert.Equal("/settings/apps?done=install&app=canva&connect=canva", Where(installed));
        Assert.Contains("Canva is locked for 1 company.", confirm, StringComparison.Ordinal);
        Assert.Contains("data-app-row=\"canva\"", settings, StringComparison.Ordinal);
        Assert.Contains("Indisponible pour le moment", settings, StringComparison.Ordinal);
        Assert.Contains("Gardé ; revient dès que Canva est de nouveau disponible.", settings, StringComparison.Ordinal);
        Assert.DoesNotContain("?disconnect=canva", settings, StringComparison.Ordinal);
        Assert.Contains("Désinstaller", store, StringComparison.Ordinal);
        Assert.Contains("data-app-locked=\"canva\"", column, StringComparison.Ordinal);
        Assert.DoesNotContain("data-app=\"canva\"", column, StringComparison.Ordinal);
        Assert.Equal("/settings/apps", Where(connect));
        Assert.Equal("/settings/apps", Where(off));
        Assert.NotNull(account);
        Assert.DoesNotContain("Indisponible pour le moment", back, StringComparison.Ordinal);
        Assert.Contains("?disconnect=canva", back, StringComparison.Ordinal);
    }

    private static Task<HttpResponseMessage> InstallAsync(HttpClient client) =>
        PostAsync(client, "/settings/apps?add=true&app=Canva", "install-app", ("app", "canva"));

    /// <summary>« Se connecter à Canva », then « Autoriser » on the fake Canva page.</summary>
    private static async Task ConnectAsync(HttpClient client)
    {
        using var connect = await client.GetAsync(new Uri("/canva/connect", UriKind.Relative), Token);
        var page = await PageAsync(client, connect.Headers.Location!.OriginalString);
        var link = System.Text.RegularExpressions.Regex.Match(page, "id=\"fake-allow\" href=\"([^\"]+)\"").Groups[1].Value;
        using var _ = await client.GetAsync(new Uri(link, UriKind.Relative), Token);
    }

    private static async Task<CanvaAccount?> AccountAsync(Accounts.AccountsHost host, Guid organization)
    {
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(organization);
        return await scope.ServiceProvider.GetRequiredService<CanvaDbContext>().Accounts.AsNoTracking().SingleOrDefaultAsync(Token);
    }
}
