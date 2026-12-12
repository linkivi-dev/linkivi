using System.Net;
using Linkivi.Canva;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Modularity;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Canva;

/// <summary>
/// The Canva application installed from the Store and the company's Canva account (applications.md, rules 85 to 87; connexions.md,
/// « Compte Canva »; ADR 0034), with the fake Canva.
/// </summary>
public class CanvaAccountTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Editor = "paul@horizon-sa.test";
    private const string Other = "lea@atlas.test";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Installed_Canva_asks_for_the_account_and_connecting_it_keeps_the_token_protected()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);

        var store = await PageAsync(owner, "/settings/apps?add=true&app=Canva");
        using var installed = await InstallAsync(owner);
        var ask = await PageAsync(owner, Where(installed));
        using var back = await ConnectAsync(owner, allow: true);
        var settings = await PageAsync(owner, Where(back));

        Assert.Contains("Vos designs Canva sur les écrans, page par page.", store, StringComparison.Ordinal);
        Assert.Equal("/settings/apps?done=install&app=canva&connect=canva", Where(installed));
        Assert.Contains("Connecter votre compte Canva", ask, StringComparison.Ordinal);
        Assert.Contains("Ce compte sert à toute l’entreprise Horizon SA.", ask, StringComparison.Ordinal);
        Assert.Equal("/settings/apps?canva=connected", Where(back));
        Assert.Contains("Le compte Canva « Horizon SA · Communication » est connecté.", settings, StringComparison.Ordinal);
        Assert.Contains("Déconnecter", settings, StringComparison.Ordinal);
        var account = await AccountAsync(host, horizon);
        Assert.Equal("fake-user", account!.UserId);
        Assert.DoesNotContain("fake-refresh", account.RefreshToken, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Refused_in_Canva_or_with_a_forged_state_no_account_is_kept()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        using var _ = await InstallAsync(owner);

        using var refused = await ConnectAsync(owner, allow: false);
        var page = await PageAsync(owner, Where(refused));
        var (_, allow) = await StartAsync(owner);
        using var forged = await owner.GetAsync(new Uri(allow.Replace("state=", "state=x", StringComparison.Ordinal), UriKind.Relative), Token);
        using var spent = await owner.GetAsync(new Uri(allow, UriKind.Relative), Token);

        Assert.Equal("/settings/apps?canva=refused", Where(refused));
        Assert.Contains("L’accès a été refusé dans Canva. Aucun compte n’est connecté.", page, StringComparison.Ordinal);
        Assert.Contains("Réessayer", page, StringComparison.Ordinal);
        Assert.Equal("/settings/apps?canva=failed", Where(forged));
        Assert.Equal("/settings/apps?canva=failed", Where(spent));
        Assert.Null(await AccountAsync(host, horizon));
    }

    [Fact]
    public async Task An_answer_is_used_once_and_only_by_the_company_that_asked()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var atlas = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Other, "Atlas"));
        var owner = await host.SignedInClientAsync(Owner);
        var lea = await host.SignedInClientAsync(Other);
        using var _ = await InstallAsync(owner);
        using var __ = await InstallAsync(lea);

        var (cookie, allow) = await StartAsync(owner);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(allow, UriKind.Relative));
        request.Headers.Add("Cookie", cookie);
        using var stolen = await lea.SendAsync(request, Token);
        var (_, again) = await StartAsync(owner);
        using var connected = await owner.GetAsync(new Uri(again, UriKind.Relative), Token);
        using var replayed = await owner.GetAsync(new Uri(again, UriKind.Relative), Token);

        Assert.Equal("/settings/apps?canva=failed", Where(stolen));
        Assert.Null(await AccountAsync(host, atlas));
        Assert.Equal("/settings/apps?canva=connected", Where(connected));
        Assert.Equal("/settings/apps?canva=failed", Where(replayed));
        Assert.NotNull(await AccountAsync(host, horizon));
    }

    [Fact]
    public async Task An_editor_sees_the_account_but_neither_connects_nor_disconnects_it()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Editor, "Paul SA"), MemberRole.Editor);
        var owner = await host.SignedInClientAsync(Owner);
        using var _ = await InstallAsync(owner);
        using var __ = await ConnectAsync(owner, allow: true);
        var editor = await host.SignedInClientAsync(Editor);

        using var connect = await editor.GetAsync(new Uri("/canva/connect", UriKind.Relative), Token);
        using var callback = await editor.GetAsync(new Uri($"{CanvaEndpoints.CallbackPath}?state=x&code=y", UriKind.Relative), Token);
        var page = await PageAsync(editor, "/settings/apps?disconnect=canva");
        using var post = await PostAsync(editor, "/settings/apps", "canva-disconnect");

        Assert.Equal("/settings/apps", Where(connect));
        Assert.Equal("/settings/apps", Where(callback));
        Assert.Contains("Horizon SA · Communication", page, StringComparison.Ordinal);
        Assert.Contains("géré par les administrateurs", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Déconnecter", page, StringComparison.Ordinal);
        Assert.NotEqual(HttpStatusCode.Redirect, post.StatusCode);
        Assert.NotNull(await AccountAsync(host, horizon));
    }

    [Fact]
    public async Task Reconnecting_disconnecting_or_uninstalling_revokes_the_access_left_behind()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        using var _ = await InstallAsync(owner);
        using var __ = await ConnectAsync(owner, allow: true);
        var fake = host.Service<FakeCanvaProvider>();

        using var reconnected = await ConnectAsync(owner, allow: true);
        var afterReconnect = fake.Revoked.Count;
        var confirm = await PageAsync(owner, "/settings/apps?disconnect=canva");
        using var disconnected = await PostAsync(owner, "/settings/apps?disconnect=canva", "canva-disconnect");
        var after = await PageAsync(owner, Where(disconnected));
        using var ___ = await ConnectAsync(owner, allow: true);
        using var uninstalled = await PostAsync(owner, "/settings/apps?uninstall=canva", "uninstall-app", ("app", "canva"));

        Assert.Equal("/settings/apps?canva=connected", Where(reconnected));
        Assert.Equal(1, afterReconnect);
        Assert.Contains("Déconnecter le compte Canva ?", confirm, StringComparison.Ordinal);
        Assert.Equal("/settings/apps?canva=disconnected", Where(disconnected));
        Assert.Contains("Le compte Canva est déconnecté.", after, StringComparison.Ordinal);
        Assert.Contains("Aucun compte Canva connecté", after, StringComparison.Ordinal);
        Assert.Equal("/settings/apps?done=uninstall&app=canva", Where(uninstalled));
        Assert.Null(await AccountAsync(host, horizon));
        Assert.Equal(3, fake.Revoked.Count);
        Assert.All(fake.Revoked, t => Assert.StartsWith("fake-refresh-", t, StringComparison.Ordinal));
    }


    [Fact]
    public async Task Another_company_never_sees_the_account()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var atlas = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Other, "Atlas"));
        var owner = await host.SignedInClientAsync(Owner);
        using var _ = await InstallAsync(owner);
        using var __ = await ConnectAsync(owner, allow: true);
        var lea = await host.SignedInClientAsync(Other);
        using var ___ = await InstallAsync(lea);

        var page = await PageAsync(lea, "/settings/apps");

        Assert.Contains("Aucun compte Canva connecté", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Horizon SA · Communication", page, StringComparison.Ordinal);
        Assert.Null(await AccountAsync(host, atlas));
        Assert.NotNull(await AccountAsync(host, horizon));
    }

    [Fact]
    public async Task Without_a_client_id_the_server_says_Canva_is_not_set_up()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync(), ("Canva:Source", "Web"));
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        using var _ = await InstallAsync(owner);

        using var connect = await owner.GetAsync(new Uri("/canva/connect", UriKind.Relative), Token);
        var page = await PageAsync(owner, Where(connect));

        Assert.Equal("/settings/apps?canva=unavailable", Where(connect));
        Assert.Contains("Canva n’est pas encore branché sur ce serveur.", page, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/canva/connect\"", page, StringComparison.Ordinal);
    }

    /// <summary>Where a redirect goes, as a path: the pages give an absolute address, the endpoints a relative one.</summary>
    private static string Where(HttpResponseMessage response) =>
        response.Headers.Location is { IsAbsoluteUri: true } absolute ? absolute.PathAndQuery : response.Headers.Location?.OriginalString ?? "";

    private static Task<HttpResponseMessage> InstallAsync(HttpClient client) =>
        PostAsync(client, "/settings/apps?add=true&app=Canva", "install-app", ("app", "canva"));

    /// <summary>« Se connecter à Canva », then « Autoriser » or « Refuser » on the fake Canva page; returns Canva's answer to Linkivi.</summary>
    private static async Task<HttpResponseMessage> ConnectAsync(HttpClient client, bool allow)
    {
        var (_, link) = await StartAsync(client, allow);
        return await client.GetAsync(new Uri(link, UriKind.Relative), Token);
    }

    /// <summary>« Se connecter à Canva » up to the fake Canva page: the cookie Linkivi set, and the address of « Autoriser » (or « Refuser »).</summary>
    private static async Task<(string Cookie, string Link)> StartAsync(HttpClient client, bool allow = true)
    {
        using var connect = await client.GetAsync(new Uri("/canva/connect", UriKind.Relative), Token);
        Assert.Equal(HttpStatusCode.Redirect, connect.StatusCode);
        var cookie = connect.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(CanvaConnection.Cookie + "=", StringComparison.Ordinal)).Split(';')[0];
        var page = await PageAsync(client, connect.Headers.Location!.OriginalString);
        var link = System.Text.RegularExpressions.Regex.Match(page, $"id=\"fake-{(allow ? "allow" : "refuse")}\" href=\"([^\"]+)\"").Groups[1].Value;
        return (cookie, link);
    }

    private static async Task<CanvaAccount?> AccountAsync(AccountsHost host, Guid organization)
    {
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(organization);
        return await scope.ServiceProvider.GetRequiredService<CanvaDbContext>().Accounts.AsNoTracking().SingleOrDefaultAsync(Token);
    }
}
