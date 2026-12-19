using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Linkivi.Integrations;
using Linkivi.Integrations.Checks;
using Linkivi.Integrations.Contracts;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;

namespace Linkivi.Integration.Tests.Integrations;

/// <summary>The rules of the console that need no database (administration.md, rules 10 to 16; ADR 0035).</summary>
public class ProviderRulesTests
{
    [Theory]
    [InlineData(400, """{"error":"invalid_grant","error_description":"AADSTS70000: code is invalid"}""", nameof(CheckOutcome.Accepted))]
    [InlineData(401, """{"error":"invalid_client","error_description":"AADSTS7000215: Invalid client secret provided."}""", nameof(CheckOutcome.Refused))]
    [InlineData(400, """{"error":"unauthorized_client"}""", nameof(CheckOutcome.Refused))]
    [InlineData(200, """{"error":"bad_verification_code"}""", nameof(CheckOutcome.Accepted))]
    [InlineData(200, """{"error":"incorrect_client_credentials"}""", nameof(CheckOutcome.Refused))]
    [InlineData(200, """{"ok":false,"error":"invalid_client_id"}""", nameof(CheckOutcome.Refused))]
    [InlineData(200, """{"ok":false,"error":"invalid_code"}""", nameof(CheckOutcome.Accepted))]
    [InlineData(400, """{"error":{"message":"Error validating client secret.","code":1}}""", nameof(CheckOutcome.Refused))]
    [InlineData(400, """{"error":{"message":"Invalid verification code format.","code":100}}""", nameof(CheckOutcome.Accepted))]
    [InlineData(401, "Unauthorized", nameof(CheckOutcome.Refused))]
    [InlineData(502, "<html>Bad gateway</html>", nameof(CheckOutcome.Unreachable))]
    public void A_made_up_code_tells_accepted_from_refused_credentials(int status, string body, string expected)
    {
        Assert.Equal(Enum.Parse<CheckOutcome>(expected), TokenAnswer.Read((HttpStatusCode)status, body).Outcome);
    }

    [Fact]
    public void The_providers_own_words_are_kept()
    {
        var answer = TokenAnswer.Read(HttpStatusCode.Unauthorized, """{"error":"invalid_client","error_description":"AADSTS7000215: Invalid client secret provided."}""");

        Assert.Equal("invalid_client: AADSTS7000215: Invalid client secret provided.", answer.Message);
    }

    [Fact]
    public void Apples_secret_is_signed_with_the_private_key_and_lives_five_minutes()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var credentials = new ProviderCredentials("com.linkivi.connexion", key.ExportPkcs8PrivateKeyPem(), "8KQ2ZL7M4N", "7QX4M2B9TA");
        var now = new DateTimeOffset(2026, 12, 13, 10, 0, 0, TimeSpan.Zero);

        var token = AppleSecret.Create(credentials, now)!;
        var parts = token.Split('.');
        using var header = JsonDocument.Parse(Base64UrlTextEncoder.Decode(parts[0]));
        using var payload = JsonDocument.Parse(Base64UrlTextEncoder.Decode(parts[1]));

        Assert.Equal(("ES256", "7QX4M2B9TA"), (header.RootElement.GetProperty("alg").GetString(), header.RootElement.GetProperty("kid").GetString()));
        Assert.Equal("8KQ2ZL7M4N", payload.RootElement.GetProperty("iss").GetString());
        Assert.Equal("com.linkivi.connexion", payload.RootElement.GetProperty("sub").GetString());
        Assert.Equal(AppleSecret.Audience, payload.RootElement.GetProperty("aud").GetString());
        Assert.Equal(300, payload.RootElement.GetProperty("exp").GetInt64() - payload.RootElement.GetProperty("iat").GetInt64());
        Assert.True(key.VerifyData(Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"), Base64UrlTextEncoder.Decode(parts[2]), HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
        Assert.False(AppleSecret.IsKey("-----BEGIN PRIVATE KEY-----\nnot a key\n-----END PRIVATE KEY-----"));
        Assert.Null(AppleSecret.Create(credentials with { ClientSecret = "AuthKey" }, now));
    }

    [Fact]
    public void Ten_providers_are_shipped_by_name_Canva_unlocks_its_application_and_Stripe_serves_payment()
    {
        var keys = ProviderCatalog.All.Select(p => p.Key).ToList();
        var canva = ProviderCatalog.Find("canva")!;
        var stripe = ProviderCatalog.Find("stripe")!;

        Assert.Equal(["apple", "canva", "facebook", "github", "gitlab", "google", "linkedin", "microsoft", "slack", "stripe"], keys);
        Assert.Equal(ProviderCatalog.All.Select(p => p.Name).Order(StringComparer.Ordinal), ProviderCatalog.All.Select(p => p.Name));
        Assert.Equal([Linkivi.Playlists.Contracts.IInstalledApplications.Canva], canva.Applications);
        Assert.Equal((false, true, "/canva/callback"), (canva.SignIn, canva.Apps, canva.Callback));
        Assert.Equal("/login/provider/microsoft/callback", ProviderCatalog.Find("microsoft")!.Callback);
        Assert.True(ProviderCatalog.Find("microsoft")!.SignIn && ProviderCatalog.Find("microsoft")!.Apps);
        Assert.Equal((true, false, false, "/billing/stripe"), (stripe.IsStripe, stripe.SignIn, stripe.Apps, stripe.Callback));
    }

    [Fact]
    public void The_server_wins_only_with_both_values_and_the_return_address_follows_the_public_address()
    {
        var server = new ServerSettings(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Canva:ClientId"] = "OC-abc",
            ["Canva:ClientSecret"] = "cnvca-secret",
            ["Slack:ClientId"] = "4815162342.108",
            ["Slack:ClientSecret"] = " ",
            ["Platform:PublicUrl"] = "https://app.linkivi.com/",
            ["Canva:RedirectUri"] = "https://proxy.linkivi.com/canva/callback",
        }).Build());

        Assert.Equal("OC-abc", server.For("canva")?.ClientId);
        Assert.Null(server.For("slack"));
        Assert.Equal("Canva__ClientId, Canva__ClientSecret", ServerSettings.Variables("canva"));
        Assert.Equal("https://app.linkivi.com/login/provider/google/callback", server.Callback(ProviderCatalog.Find("google")!, "http://localhost:5100"));
        Assert.Equal("https://proxy.linkivi.com/canva/callback", server.Callback(ProviderCatalog.Find("canva")!, "http://localhost:5100"));
        Assert.DoesNotContain("cnvca-secret", server.For("canva")!.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_fake_provider_refuses_what_starts_with_refuse()
    {
        var fake = new FakeCredentialsCheck();
        var canva = ProviderCatalog.Find("canva")!;

        var accepted = await fake.CheckAsync(canva, new ProviderCredentials("OC-abc", "secret"), "", TestContext.Current.CancellationToken);
        var refused = await fake.CheckAsync(canva, new ProviderCredentials("OC-abc", "refuse-me"), "", TestContext.Current.CancellationToken);

        Assert.Equal((CheckOutcome.Accepted, CheckOutcome.Refused), (accepted.Outcome, refused.Outcome));
    }
}
