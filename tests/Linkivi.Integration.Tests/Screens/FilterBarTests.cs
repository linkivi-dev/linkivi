using Linkivi.Integration.Tests.Accounts;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>The same search and « Filtres » on Médias, Listes and Écrans (interface.md, rules 6 to 10), and the waiting page.</summary>
public class FilterBarTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task The_three_pages_filter_and_sort_from_the_address()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var images = await ImagesAsync(host, owner, horizon, "Façade", "Hall");
        var empty = await CreateAsync(owner, "Atelier");
        var filled = await CreateAsync(owner, "Bienvenue");
        await AddAsync(owner, filled, await VersionAsync(host, horizon, filled), images[0]);
        await PairAsync(host, owner, "Accueil 1", zone, filled);
        await PairAsync(host, owner, "Salle B", zone);

        var used = await PageAsync(owner, "/media?use=yes");
        var unused = await PageAsync(owner, "/media?use=no&sort=name");
        var emptyLists = await PageAsync(owner, "/playlists?content=empty");
        var recent = await PageAsync(owner, "/playlists");
        var byName = await PageAsync(owner, "/playlists?sort=name");
        var withoutPlaylist = await PageAsync(owner, "/screens?playlist=no");
        var never = await PageAsync(owner, "/screens?state=online");

        Assert.Contains("Façade", used, StringComparison.Ordinal);
        Assert.DoesNotContain(">Hall<", used, StringComparison.Ordinal);
        Assert.Contains("1 sur 2 médias", used, StringComparison.Ordinal);
        Assert.Contains("class=\"chip-x\" href=\"/media\"", used, StringComparison.Ordinal);
        Assert.Contains("<span class=\"count\"", used, StringComparison.Ordinal);
        Assert.Contains("type=\"hidden\" name=\"use\" value=\"yes\"", used, StringComparison.Ordinal);
        Assert.Contains("Hall", unused, StringComparison.Ordinal);
        Assert.DoesNotContain("Façade", unused, StringComparison.Ordinal);
        Assert.Contains("href=\"/media?sort=name\"", unused, StringComparison.Ordinal);
        Assert.Contains("Atelier", emptyLists, StringComparison.Ordinal);
        Assert.DoesNotContain("Bienvenue", emptyLists, StringComparison.Ordinal);
        Assert.Contains("1 sur 2 listes", emptyLists, StringComparison.Ordinal);
        Assert.True(recent.IndexOf("Bienvenue", StringComparison.Ordinal) < recent.IndexOf("Atelier", StringComparison.Ordinal));
        Assert.True(byName.IndexOf("Atelier", StringComparison.Ordinal) < byName.IndexOf("Bienvenue", StringComparison.Ordinal));
        Assert.Contains("aria-label=\"Salle B\"", withoutPlaylist, StringComparison.Ordinal);
        Assert.DoesNotContain("aria-label=\"Accueil 1\"", withoutPlaylist, StringComparison.Ordinal);
        Assert.Contains("1 sur 2 écrans", withoutPlaylist, StringComparison.Ordinal);
        Assert.Contains("Aucun écran ne correspond à ces filtres.", never, StringComparison.Ordinal);
        Assert.NotEqual(Guid.Empty, empty);
    }

    [Fact]
    public async Task The_waiting_page_is_served_without_signing_in()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());

        var response = await host.CreateClient().GetAsync(new Uri("/waiting", UriKind.Relative), TestContext.Current.CancellationToken);
        var page = await TextAsync(response);

        Assert.True(response.IsSuccessStatusCode);
        Assert.Equal("no-cache", response.Headers.CacheControl?.ToString());
        Assert.Contains("Lost connection to the server", page, StringComparison.Ordinal);
        Assert.Contains("Try now", page, StringComparison.Ordinal);
        Assert.Contains("/reconnect.js", page, StringComparison.Ordinal);
    }
}
