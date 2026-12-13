using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Integrations.SignIn;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Accounts.ProviderSteps;
using static Linkivi.Integration.Tests.Integrations.IntegrationSteps;

namespace Linkivi.Integration.Tests.Integrations;

/// <summary>
/// The exchanges with the real providers (« Integrations:Source » = « Web »; ADR 0035), against a simulated network: what Linkivi sends to
/// the token address, and how it reads what comes back.
/// </summary>
public class WebSignInTests(PostgresFixture postgres)
{
    private const string Claire = "claire.martin@horizon-sa.test";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Google_gets_the_PKCE_verifier_and_its_identity_token_must_carry_the_nonce()
    {
        var network = new SimulatedNetwork();
        await using var host = WebHost(await postgres.CreateDatabaseAsync(), network);
        var client = host.CreateClient();

        var (state, query) = await StartAsync(client, "google");
        network.Answer = _ => Json(new { access_token = "a", id_token = SignInRulesTests.Token(("nonce", $"\"{query["nonce"]}\""), ("exp", Later)) });
        using var back = await client.GetAsync(new Uri($"/login/provider/google/callback?state={state}&code=c-1", UriKind.Relative), Token);
        var form = network.Forms.Single();

        var (state2, _) = await StartAsync(client, "google");
        network.Answer = _ => Json(new { access_token = "a", id_token = SignInRulesTests.Token(("nonce", "\"replayed\""), ("exp", Later)) });
        using var replayed = await client.GetAsync(new Uri($"/login/provider/google/callback?state={state2}&code=c-2", UriKind.Relative), Token);

        Assert.StartsWith("https://accounts.google.com/o/oauth2/v2/auth?", query["_address"], StringComparison.Ordinal);
        Assert.Equal(("g-id", "openid email profile", "S256"), (query["client_id"].ToString(), query["scope"].ToString(), query["code_challenge_method"].ToString()));
        Assert.Equal("http://localhost/login/provider/google/callback", query["redirect_uri"]);
        Assert.Equal(query["code_challenge"], Base64UrlTextEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(form["code_verifier"]))));
        Assert.Equal(("c-1", "g-secret", "authorization_code"), (form["code"], form["client_secret"], form["grant_type"]));
        Assert.Equal("/signup/provider", Where(back));
        Assert.Equal("/login?provider=failed&key=google", Where(replayed));
    }

    [Fact]
    public async Task GitHub_gives_its_primary_verified_address_from_its_list()
    {
        var network = new SimulatedNetwork();
        await using var host = WebHost(await postgres.CreateDatabaseAsync(), network);
        await host.VerifiedAccountAsync(Claire, "Horizon SA");
        var client = host.CreateClient();
        network.Answer = request => request.RequestUri!.AbsolutePath switch
        {
            "/login/oauth/access_token" => Json(new { access_token = "gho_1", token_type = "bearer" }),
            "/user" => Json(new { id = 4242, login = "cmartin", name = (string?)null }),
            "/user/emails" => Json(new object[]
            {
                new { email = "c.perso@example.test", primary = false, verified = true },
                new { email = Claire, primary = true, verified = true },
            }),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound),
        };

        var (state, _) = await StartAsync(client, "github");
        using var back = await client.GetAsync(new Uri($"/login/provider/github/callback?state={state}&code=c-1", UriKind.Relative), Token);
        var login = (await LoginsAsync(host, Claire)).Single();

        Assert.Equal("/", Where(back));
        Assert.Equal(("github", "4242"), (login.LoginProvider, login.ProviderKey));
        Assert.Equal("Bearer gho_1", network.Requests.Last().Authorization);
    }

    [Fact]
    public async Task Apple_posts_its_answer_and_gets_a_client_secret_signed_with_the_private_key()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var network = new SimulatedNetwork();
        await using var host = WebHost(await postgres.CreateDatabaseAsync(), network, ("Apple:ClientId", "com.linkivi.connexion"),
            ("Apple:ClientSecret", key.ExportPkcs8PrivateKeyPem()), ("Apple:TeamId", "8KQ2ZL7M4N"), ("Apple:KeyId", "7QX4M2B9TA"));
        var client = host.CreateClient();

        var (state, query) = await StartAsync(client, "apple");
        network.Answer = _ => Json(new
        {
            access_token = "a",
            id_token = SignInRulesTests.Token(("iss", "\"https://appleid.apple.com\""), ("aud", "\"com.linkivi.connexion\""), ("nonce", $"\"{query["nonce"]}\""),
                ("exp", Later), ("email_verified", "\"true\""), ("name", "null")),
        });
        using var posted = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["state"] = state,
            ["code"] = "c-1",
            ["user"] = """{"name":{"firstName":"Claire","lastName":"Martin"},"email":"x"}""",
        });
        using var relay = await client.PostAsync(new Uri("/login/provider/apple/callback", UriKind.Relative), posted, Token);
        var relayPage = await relay.Content.ReadAsStringAsync(Token);
        using var relayed = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["state"] = state,
            ["code"] = "c-1",
            ["user"] = """{"name":{"firstName":"Claire","lastName":"Martin"},"email":"x"}""",
            ["relayed"] = "1",
        });
        using var back = await client.PostAsync(new Uri("/login/provider/apple/callback", UriKind.Relative), relayed, Token);
        var page = await Organizations.OrganizationSteps.PageAsync(client, "/signup/provider");
        var secret = network.Forms.Single()["client_secret"].Split('.');

        Assert.Equal("form_post", query["response_mode"]);
        Assert.Contains("name=\"relayed\"", relayPage, StringComparison.Ordinal);
        Assert.Equal("/signup/provider", Where(back));
        Assert.Contains("value=\"Claire Martin\"", page, StringComparison.Ordinal);
        Assert.True(key.VerifyData(Encoding.ASCII.GetBytes($"{secret[0]}.{secret[1]}"), Base64UrlTextEncoder.Decode(secret[2]), HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
    }

    private static string Later => DateTimeOffset.UtcNow.AddMinutes(10).ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static AccountsHost WebHost(string connectionString, SimulatedNetwork network, params (string Key, string Value)[] settings) =>
        new(connectionString, [("Platform:SuperAdmin:Email", Team), ("Platform:SuperAdmin:Password", "horizon-2026"), ("Integrations:Source", "Web"),
            ("Google:ClientId", "g-id"), ("Google:ClientSecret", "g-secret"), ("Github:ClientId", "gh-id"), ("Github:ClientSecret", "gh-secret"), .. settings])
        {
            Services = services => services.AddHttpClient(WebIdentityExchange.Client).ConfigurePrimaryHttpMessageHandler(() => network),
        };

    /// <summary>« Se connecter avec … »: the state and the query Linkivi sends the browser to the provider with (« _address »: the address).</summary>
    private static async Task<(string State, Dictionary<string, Microsoft.Extensions.Primitives.StringValues> Query)> StartAsync(HttpClient client, string key)
    {
        using var start = await client.GetAsync(new Uri($"/login/provider/{key}", UriKind.Relative), Token);
        var address = start.Headers.Location!;
        var query = QueryHelpers.ParseQuery(address.Query);
        query["_address"] = address.ToString();
        return (query["state"]!, query);
    }

    private static HttpResponseMessage Json(object body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };

    /// <summary>The providers' side of the network: what Linkivi asked, and the answer the test gives.</summary>
    private sealed class SimulatedNetwork : HttpMessageHandler
    {
        public Func<HttpRequestMessage, HttpResponseMessage> Answer { get; set; } = _ => new HttpResponseMessage(HttpStatusCode.NotFound);

        public List<Dictionary<string, string>> Forms { get; } = [];

        public List<(string Address, string? Authorization)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add((request.RequestUri!.ToString(), request.Headers.Authorization?.ToString()));
            if (request.Content is FormUrlEncodedContent content)
            {
                var form = QueryHelpers.ParseQuery(await content.ReadAsStringAsync(cancellationToken));
                Forms.Add(form.ToDictionary(f => f.Key, f => f.Value.ToString()));
            }

            return Answer(request);
        }
    }
}
