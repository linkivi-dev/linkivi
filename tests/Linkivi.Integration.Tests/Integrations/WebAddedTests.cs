using Linkivi.Integration.Tests.Accounts;
using Microsoft.AspNetCore.WebUtilities;
using static Linkivi.Integration.Tests.Integrations.AddedSteps;
using static Linkivi.Integration.Tests.Integrations.IntegrationSteps;
using static Linkivi.Integration.Tests.Integrations.SimulatedNetwork;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Integrations;

/// <summary>
/// The test sign-in of a provider added in the console (administration.md, rule 17) with the real exchanges, against a simulated network:
/// the discovery address, the identity token or the profile fields, and what the console shows.
/// </summary>
public class WebAddedTests(PostgresFixture postgres)
{
    private static readonly string[] S256 = ["S256"];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_OpenID_Connect_provider_is_read_from_its_discovery_address_and_its_address_may_come_from_userinfo()
    {
        var network = new SimulatedNetwork();
        await using var host = WebSignInTests.WebHost(await postgres.CreateDatabaseAsync(), network);
        var team = await host.SignedInClientAsync(Team);
        string? nonce = null;
        network.Answer = request => request.RequestUri!.AbsolutePath switch
        {
            "/.well-known/openid-configuration" => Json(new
            {
                issuer = "https://sso.horizon-sa.test",
                authorization_endpoint = "https://sso.horizon-sa.test/auth",
                token_endpoint = "https://sso.horizon-sa.test/token",
                userinfo_endpoint = "https://sso.horizon-sa.test/me",
                code_challenge_methods_supported = S256,
            }),
            "/token" => Json(new
            {
                access_token = "at-1",
                id_token = SignInRulesTests.Token(("iss", "\"https://sso.horizon-sa.test\""), ("aud", "\"linkivi-prod\""), ("nonce", $"\"{nonce}\""), ("exp", Later),
                    ("email", "null"), ("email_verified", "null"), ("sub", "\"9b1e\"")),
            }),
            "/me" => Json(new { sub = "9b1e", email = "equipe@linkivi.test", email_verified = true, name = "Équipe Linkivi" }),
            _ => new HttpResponseMessage(System.Net.HttpStatusCode.NotFound),
        };

        using var tested = await AddAsync(team, "new", "test", Directory());
        using var start = await team.GetAsync(new Uri(Where(tested), UriKind.Relative), Token);
        var query = QueryHelpers.ParseQuery(start.Headers.Location!.Query);
        nonce = query["nonce"];
        using var back = await team.GetAsync(new Uri($"/login/provider/custom-1/callback?state={query["state"]}&code=c-1", UriKind.Relative), Token);
        var page = await PageAsync(team, Where(back));

        Assert.StartsWith("https://sso.horizon-sa.test/auth?", start.Headers.Location!.ToString(), StringComparison.Ordinal);
        Assert.Equal(("linkivi-prod", "openid email profile", "S256"), (query["client_id"].ToString(), query["scope"].ToString(), query["code_challenge_method"].ToString()));
        Assert.Equal(("c-1", "s3cret"), (network.Forms.Single()["code"], network.Forms.Single()["client_secret"]));
        Assert.Contains(("https://sso.horizon-sa.test/me", "Bearer at-1"), network.Requests);
        Assert.Equal("/console/integrations?add=custom-1", Where(back));
        Assert.Contains("Test sign-in succeeded", page, StringComparison.Ordinal);
        Assert.Contains("equipe@linkivi.test", page, StringComparison.Ordinal);
        Assert.Contains("9b1e", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_OAuth_provider_is_read_in_the_fields_named_and_says_when_no_address_was_read()
    {
        var network = new SimulatedNetwork();
        await using var host = WebSignInTests.WebHost(await postgres.CreateDatabaseAsync(), network);
        var team = await host.SignedInClientAsync(Team);
        var profile = (object)new { data = new { id = 42, mail = "equipe@linkivi.test" } };
        network.Answer = request => request.RequestUri!.AbsolutePath switch
        {
            "/oauth/token" => Json(new { access_token = "at-2", token_type = "bearer" }),
            "/api/me" => Json(profile),
            _ => new HttpResponseMessage(System.Net.HttpStatusCode.NotFound),
        };
        var fields = Directory(("Protocol", "OAuth2"), ("Authorize", "https://portail.example.com/oauth/authorize"), ("Token", "https://portail.example.com/oauth/token"),
            ("Profile", "https://portail.example.com/api/me"), ("IdField", "data.id"), ("EmailField", "data.mail"), ("NameField", "data.name"), ("Scopes", "read:user"));

        var read = await PageAsync(team, await SignInAsync(team, "new", fields));
        profile = new { data = new { id = 42 } };
        var missing = await PageAsync(team, await SignInAsync(team, "custom-1", fields));

        Assert.Contains("equipe@linkivi.test", read, StringComparison.Ordinal);
        Assert.Contains("<dd class=\"mono\">42</dd>", read, StringComparison.Ordinal);
        Assert.Contains("not said to be verified", read, StringComparison.Ordinal);
        Assert.Contains("No e-mail read in the field data.mail.", missing, StringComparison.Ordinal);
        Assert.Contains(("https://portail.example.com/api/me", "Bearer at-2"), network.Requests);
    }

    /// <summary>« Tester », then the provider's answer with a code; returns where the console shows the result.</summary>
    private static async Task<string> SignInAsync(HttpClient team, string key, (string Key, string Value)[] fields)
    {
        using var tested = await AddAsync(team, key, "test", fields);
        using var start = await team.GetAsync(new Uri(Where(tested), UriKind.Relative), Token);
        var state = QueryHelpers.ParseQuery(start.Headers.Location!.Query)["state"];
        using var back = await team.GetAsync(new Uri($"/login/provider/custom-1/callback?state={state}&code=c-2", UriKind.Relative), Token);
        return Where(back);
    }

    [Fact]
    public async Task The_client_that_calls_the_added_providers_refuses_a_name_that_leads_to_a_private_address()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync(), ("Integrations:Source", "Web"));
        using var client = host.Service<IHttpClientFactory>().CreateClient(Linkivi.Integrations.SignIn.WebIdentityExchange.Guarded);

        var refused = await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync(new Uri("http://localhost:5432/"), Token));

        Assert.Contains("no public address", refused.ToString(), StringComparison.Ordinal);
    }
}
