using Linkivi.Integration.Tests.Accounts;
using Linkivi.Integrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Accounts.ProviderSteps;
using static Linkivi.Integration.Tests.Integrations.AddedSteps;
using static Linkivi.Integration.Tests.Integrations.IntegrationSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Integrations;

/// <summary>« Ajouter un fournisseur » (administration.md, rule 17; ADR 0035), with the fake providers.</summary>
public class AddedProviderTests(PostgresFixture postgres)
{
    private const string Claire = "claire.martin@horizon-sa.test";

    [Fact]
    public async Task A_provider_is_added_after_a_test_sign_in_that_read_the_identity_then_people_sign_in_with_it()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var team = await host.SignedInClientAsync(Team);

        var empty = await PageAsync(team, "/console/integrations");
        var window = await PageAsync(team, "/console/integrations?add=new");
        using var untested = await AddAsync(team, "new", "save", Directory());
        var untestedRow = await AddedAsync(host, "custom-1");
        var tested = await TestAsync(team, "new", Directory());
        var result = await PageAsync(team, tested);
        using var added = await AddAsync(team, "custom-1", "save", Directory());
        var list = await PageAsync(team, Where(added));
        var signIn = await PageAsync(host.CreateClient(), "/login");
        using var claire = await SignInWithAsync(host.CreateClient(), "custom-1", Claire);
        var row = await AddedAsync(host, "custom-1");
        var (_, events) = await RowAsync(host, "custom-1");

        Assert.Contains("No provider added", empty, StringComparison.Ordinal);
        Assert.Contains("http://localhost/login/provider/custom-1/callback", window, StringComparison.Ordinal);
        Assert.Null(untestedRow);
        Assert.Equal("/console/integrations?add=custom-1", tested);
        Assert.Contains("Test sign-in succeeded", result, StringComparison.Ordinal);
        Assert.Contains(Team, result, StringComparison.Ordinal);
        Assert.Equal("/console/integrations?done=added&key=custom-1", Where(added));
        Assert.Contains("Annuaire Horizon SA is added.", list, StringComparison.Ordinal);
        Assert.Contains("data-provider=\"custom-1\"", list, StringComparison.Ordinal);
        Assert.Contains("Sign in with Annuaire Horizon SA", signIn, StringComparison.Ordinal);
        Assert.Contains("/integrations/logo/custom-1", signIn, StringComparison.Ordinal);
        Assert.Equal("/signup/provider", Where(claire));
        Assert.Equal(("https://sso.horizon-sa.test/authorize", "https://sso.horizon-sa.test", true), (row!.AuthorizeAddress, row.Issuer, row.Pkce));
        Assert.Equal([ProviderAction.Added], events.Select(e => e.Action));
    }

    [Fact]
    public async Task Ajouter_waits_for_a_test_with_the_same_settings_and_a_draft_is_never_offered()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var team = await host.SignedInClientAsync(Team);

        using var invalid = await AddAsync(team, "new", "test", Directory(("Discovery", "https://127.0.0.1/.well-known/openid-configuration"), ("Name", "")));
        var errors = await invalid.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        await TestAsync(team, "new", Directory());
        var draft = await PageAsync(host.CreateClient(), "/login");
        using var offered = await host.CreateClient().GetAsync(new Uri("/login/provider/custom-1", UriKind.Relative), TestContext.Current.CancellationToken);
        using var changed = await AddAsync(team, "custom-1", "save", Directory(("Discovery", "https://sso2.horizon-sa.test/.well-known/openid-configuration")));
        var changedPage = await changed.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var oauth = await TestAsync(team, "custom-1", Directory(("Protocol", "OAuth2"), ("Authorize", "https://portail.example.com/oauth/authorize"),
            ("Token", "https://portail.example.com/oauth/token"), ("Profile", "https://portail.example.com/api/me"), ("IdField", "id"), ("EmailField", "mail")));
        using var cancelled = await AddAsync(team, "custom-1", "cancel", Directory());

        Assert.Contains("Type an https:// address toward a public server.", errors, StringComparison.Ordinal);
        Assert.Contains("Give a name of 60 characters at most.", errors, StringComparison.Ordinal);
        Assert.DoesNotContain("custom-1", draft, StringComparison.Ordinal);
        Assert.Equal("/login?provider=failed&key=custom-1", Where(offered));
        Assert.Contains("Test again: the settings changed since the last test.", changedPage, StringComparison.Ordinal);
        Assert.Equal("/console/integrations?add=custom-1", oauth);
        Assert.Equal("/console/integrations", Where(cancelled));
        Assert.Null(await AddedAsync(host, "custom-1"));
    }

    [Fact]
    public async Task Deleting_a_provider_erases_the_identities_linked_to_it_and_keeps_the_accounts()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var team = await host.SignedInClientAsync(Team);
        await TestAsync(team, "new", Directory());
        await AddAsync(team, "custom-1", "save", Directory());
        await host.VerifiedAccountAsync(Claire, "Horizon SA");
        var claire = host.CreateClient();
        await SignInWithAsync(claire, "custom-1", Claire);
        var account = await PageAsync(claire, "/account");

        var confirm = await PageAsync(team, "/console/integrations?remove=custom-1");
        var token = await AccountsHost.FormTokenAsync(team, "/console/integrations?remove=custom-1");
        using var deleted = await team.PostAsync(new Uri("/console/integrations?remove=custom-1", UriKind.Relative), new FormUrlEncodedContent(
            new Dictionary<string, string> { ["_handler"] = "remove", ["__RequestVerificationToken"] = token }), TestContext.Current.CancellationToken);
        var signIn = await PageAsync(host.CreateClient(), "/login");
        var next = await PageAsync(team, "/console/integrations?add=new");

        Assert.Contains("data-provider=\"custom-1\"", account, StringComparison.Ordinal);
        Assert.Contains("The linked account is unlinked; the Linkivi account stays.", confirm, StringComparison.Ordinal);
        Assert.Equal("/console/integrations?done=deleted&key=custom-1", Where(deleted));
        Assert.DoesNotContain("custom-1", signIn, StringComparison.Ordinal);
        Assert.Empty(await LoginsAsync(host, Claire));
        Assert.NotNull(await AccountAsync(host, Claire));
        Assert.Null(await AddedAsync(host, "custom-1"));
        var (plugged, events) = await RowAsync(host, "custom-1");
        Assert.Null(plugged);
        Assert.Equal([ProviderAction.Added, ProviderAction.Deleted], events.Select(e => e.Action));
        Assert.Contains("/login/provider/custom-2/callback", next, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Only_the_Linkivi_team_tests_a_provider_and_reads_its_drafts()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var team = await host.SignedInClientAsync(Team);
        await TestAsync(team, "new", Directory());
        await host.VerifiedAccountAsync(Claire, "Horizon SA");
        var claire = await host.SignedInClientAsync(Claire);

        using var test = await claire.GetAsync(new Uri("/login/provider/custom-1?test=true", UriKind.Relative), TestContext.Current.CancellationToken);
        using var console = await claire.GetAsync(new Uri("/console/integrations?add=custom-1", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal("/login", Where(test));
        Assert.NotEqual(System.Net.HttpStatusCode.OK, console.StatusCode);
    }

    [Fact]
    public async Task The_logo_is_served_cleaned_and_unable_to_run_anything()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var team = await host.SignedInClientAsync(Team);
        var svg = """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" onload="alert(1)"><script>alert(2)</script><circle cx="12" cy="12" r="10"/></svg>"""u8.ToArray();

        await AddAsync(team, "new", "test", Directory(), svg);
        using var logo = await host.CreateClient().GetAsync(new Uri("/integrations/logo/custom-1", UriKind.Relative), TestContext.Current.CancellationToken);
        var body = await logo.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var generic = await host.CreateClient().GetAsync(new Uri("/integrations/logo/custom-9", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal("image/svg+xml", logo.Content.Headers.ContentType?.MediaType);
        Assert.Contains("<circle", body, StringComparison.Ordinal);
        Assert.DoesNotContain("script", body, StringComparison.Ordinal);
        Assert.DoesNotContain("onload", body, StringComparison.Ordinal);
        Assert.Contains("sandbox", logo.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
        Assert.Equal("image/svg+xml", generic.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Testing_a_provider_already_added_leaves_the_sign_in_as_it_is_until_Enregistrer()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var team = await host.SignedInClientAsync(Team);
        await TestAsync(team, "new", Directory());
        await AddAsync(team, "custom-1", "save", Directory());
        var other = Directory(
            ("ClientId", "linkivi-new"), ("Discovery", "https://sso2.horizon-sa.test/.well-known/openid-configuration"), ("SignIn", "on"));

        await TestAsync(team, "custom-1", other);
        var trying = await PageAsync(team, "/console/integrations?add=custom-1");
        var during = await AddedAsync(host, "custom-1");
        var (pluggedDuring, _) = await RowAsync(host, "custom-1");
        using var claire = await SignInWithAsync(host.CreateClient(), "custom-1", Claire);
        await AddAsync(team, "custom-1", "cancel", other);
        var cancelled = await AddedAsync(host, "custom-1");
        await TestAsync(team, "custom-1", other);
        using var saved = await AddAsync(team, "custom-1", "save", other);
        var after = await AddedAsync(host, "custom-1");
        var (pluggedAfter, events) = await RowAsync(host, "custom-1");

        Assert.Contains("Settings on trial", trying, StringComparison.Ordinal);
        Assert.Contains("linkivi-new", trying, StringComparison.Ordinal);
        Assert.Equal("https://sso.horizon-sa.test/.well-known/openid-configuration", during!.Discovery);
        Assert.Equal("linkivi-prod", pluggedDuring!.ClientId);
        Assert.Equal("/signup/provider", Where(claire));
        Assert.Null(cancelled!.Trial);
        Assert.Equal("https://sso.horizon-sa.test/.well-known/openid-configuration", cancelled.Discovery);
        Assert.Equal("/console/integrations?done=saved&key=custom-1", Where(saved));
        Assert.Equal(("https://sso2.horizon-sa.test/.well-known/openid-configuration", null), (after!.Discovery, after.Trial));
        Assert.Equal("linkivi-new", pluggedAfter!.ClientId);
        Assert.Equivalent(new[] { ProviderAction.Added, ProviderAction.ClientIdChanged, ProviderAction.SecretReplaced }, events.Select(e => e.Action).ToArray(), strict: true);
    }
}
