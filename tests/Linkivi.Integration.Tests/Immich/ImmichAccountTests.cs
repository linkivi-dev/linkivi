using Linkivi.Immich;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Modularity;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Immich;

/// <summary>
/// The Immich application installed from the Store and the company's Immich server (applications.md, rules 103 to 106 and 117; connexions.md,
/// rules 11 to 15; ADR 0039), with the fake Immich.
/// </summary>
public class ImmichAccountTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Editor = "paul@horizon-sa.test";
    private const string Other = "lea@atlas.test";
    private const string Settings = "/settings/apps";
    private const string Connect = "/settings/apps?connect=immich";
    private const string Server = "https://photos.horizon-sa.ch";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Installed_Immich_asks_for_the_server_and_Tester_keeps_nothing_until_Connecter()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);

        var store = await PageAsync(owner, "/settings/apps?add=true&app=Immich");
        using var installed = await InstallAsync(owner);
        var ask = await PageAsync(owner, Where(installed));
        var tested = await TextAsync(await SubmitAsync(owner, Server + "/api/", "secret-key-Qx7d", "test"));
        var kept = await AccountAsync(host, horizon);
        using var connected = await SubmitAsync(owner, Server, "secret-key-Qx7d", "connect");
        var settings = await PageAsync(owner, Where(connected));

        Assert.Contains("Les albums de votre serveur Immich sur vos écrans.", store, StringComparison.Ordinal);
        Assert.Equal("/settings/apps?done=install&app=immich&connect=immich", Where(installed));
        Assert.Contains("Connecter votre serveur Immich", ask, StringComparison.Ordinal);
        Assert.Contains("pour toute l’entreprise Horizon SA", ask, StringComparison.Ordinal);
        Assert.Contains("asset.download", ask, StringComparison.Ordinal);
        Assert.Contains("<b>Connexion réussie.</b> Compte Immich « Affichage Horizon » · Immich 4.0.0 · 6 albums", tested, StringComparison.Ordinal);
        Assert.Null(kept);
        Assert.Equal("/settings/apps?immich=connected", Where(connected));
        Assert.Contains("Serveur Immich connecté : photos.horizon-sa.ch.", settings, StringComparison.Ordinal);
        Assert.Contains("Compte Immich « Affichage Horizon » · Immich 4.0.0 · clé …Qx7d", settings, StringComparison.Ordinal);
        Assert.Contains("data-immich-auto=\"on\"", settings, StringComparison.Ordinal);
        var account = await AccountAsync(host, horizon);
        Assert.Equal(Server, account!.Address);
        Assert.Equal("Qx7d", account.KeyEnd);
        Assert.DoesNotContain("secret-key", account.ApiKey, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("http://photos.horizon-sa.ch", "key", "Linkivi ne lit qu’une adresse en https joignable depuis Internet.")]
    [InlineData("https://192.168.1.40:2283", "key", "Linkivi ne lit qu’une adresse en https joignable depuis Internet.")]
    [InlineData("https://immich.local", "key", "Linkivi ne lit qu’une adresse en https joignable depuis Internet.")]
    [InlineData("https://photos.down.test", "key", "Le serveur ne répond pas depuis Internet.")]
    [InlineData("https://photos.old.test", "key", "Ce serveur a Immich 2.4.1. Linkivi demande Immich 3 ou plus récent")]
    [InlineData("https://photos.horizon-sa.ch", "refuse-key", "Immich refuse cette clé.")]
    [InlineData("https://photos.horizon-sa.ch", "partial-key", "il lui manque des droits : asset.view, asset.download.")]
    public async Task A_refused_server_says_why_and_is_not_kept(string address, string key, string message)
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        using var _ = await InstallAsync(owner);

        var page = await TextAsync(await SubmitAsync(owner, address, key, "connect"));

        Assert.Contains(message, page, StringComparison.Ordinal);
        Assert.Null(await AccountAsync(host, horizon));
    }

    [Fact]
    public async Task Editors_see_the_server_without_buttons_and_another_company_does_not_see_it()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await host.VerifiedAccountAsync(Other, "Atlas");
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Editor, "Paul SA"), MemberRole.Editor);
        var owner = await host.SignedInClientAsync(Owner);
        var editor = await host.SignedInClientAsync(Editor);
        var lea = await host.SignedInClientAsync(Other);
        using var _ = await InstallAsync(owner);
        using var __ = await SubmitAsync(owner, Server, "secret-key-Qx7d", "connect");
        using var ___ = await InstallAsync(lea);

        var seen = await PageAsync(editor, Connect);
        var atlas = await PageAsync(lea, Settings);

        Assert.Contains("Compte Immich « Affichage Horizon » · géré par les administrateurs", seen, StringComparison.Ordinal);
        Assert.DoesNotContain("Changer la clé", seen, StringComparison.Ordinal);
        Assert.DoesNotContain("data-immich-connect", seen, StringComparison.Ordinal);
        Assert.Contains("Aucun serveur Immich connecté", atlas, StringComparison.Ordinal);
        Assert.DoesNotContain("photos.horizon-sa.ch", atlas, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Automatic_update_is_switched_off_on_again_at_install_and_disconnecting_or_uninstalling_forgets_the_server()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        using var _ = await InstallAsync(owner);
        using var __ = await SubmitAsync(owner, Server, "secret-key-Qx7d", "connect");

        using var off = await PostAsync(owner, Settings, "apps", ("immich-auto", "off"));
        var switched = await PageAsync(owner, Settings);
        using var disconnected = await PostAsync(owner, "/settings/apps?disconnect=immich", "immich-disconnect");
        var gone = await PageAsync(owner, Where(disconnected));
        var forgotten = await AccountAsync(host, horizon);
        using var ___ = await SubmitAsync(owner, Server, "secret-key-Qx7d", "connect");
        using var uninstalled = await PostAsync(owner, "/settings/apps?uninstall=immich", "uninstall-app", ("app", "immich"));
        var afterUninstall = await AccountAsync(host, horizon);
        using var ____ = await InstallAsync(owner);
        var reinstalled = await PageAsync(owner, Settings);

        Assert.Contains("data-immich-auto=\"off\"", switched, StringComparison.Ordinal);
        Assert.Contains("Désactivée : utilisez « Mettre à jour depuis Immich »", switched, StringComparison.Ordinal);
        Assert.Equal("/settings/apps?immich=disconnected", Where(disconnected));
        Assert.Contains("Le serveur Immich est déconnecté.", gone, StringComparison.Ordinal);
        Assert.Null(forgotten);
        Assert.Equal("/settings/apps?done=uninstall&app=immich", Where(uninstalled));
        Assert.Null(afterUninstall);
        Assert.Contains("data-immich-auto=\"on\"", reinstalled, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://photos.horizon-sa.ch/api/", "https://photos.horizon-sa.ch")]
    [InlineData(" https://Photos.Horizon-SA.ch/immich/ ", "https://photos.horizon-sa.ch/immich")]
    [InlineData("https://203.0.114.9:2283", "https://203.0.114.9:2283")]
    [InlineData("http://photos.horizon-sa.ch", null)]
    [InlineData("https://10.0.0.4", null)]
    [InlineData("https://[fd00::1]", null)]
    [InlineData("https://[::ffff:192.168.1.2]", null)]
    [InlineData("https://localhost:2283", null)]
    [InlineData("https://nas", null)]
    [InlineData("https://nas.lan", null)]
    [InlineData("https://user:pw@photos.horizon-sa.ch", null)]
    [InlineData("https://photos.horizon-sa.ch/?x=1", null)]
    [InlineData("", null)]
    public void Only_an_https_address_toward_the_Internet_is_kept(string typed, string? kept)
    {
        Assert.Equal(kept, ImmichAddress.Check(typed) is { } uri ? ImmichAddress.Show(uri) : null);
    }

    private static string Where(HttpResponseMessage response) =>
        response.Headers.Location is { IsAbsoluteUri: true } absolute ? absolute.PathAndQuery : response.Headers.Location?.OriginalString ?? "";

    internal static Task<HttpResponseMessage> InstallAsync(HttpClient client) =>
        PostAsync(client, "/settings/apps?add=true&app=Immich", "install-app", ("app", "immich"));

    /// <summary>« Tester » or « Connecter » in the connect window.</summary>
    internal static Task<HttpResponseMessage> SubmitAsync(HttpClient client, string address, string key, string action) =>
        PostAsync(client, Connect, "immich-connect", ("Input.Address", address), ("Input.Key", key), ("Input.Action", action));

    private static async Task<ImmichAccount?> AccountAsync(AccountsHost host, Guid organization)
    {
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(organization);
        return await scope.ServiceProvider.GetRequiredService<ImmichDbContext>().Accounts.AsNoTracking().SingleOrDefaultAsync(Token);
    }
}
