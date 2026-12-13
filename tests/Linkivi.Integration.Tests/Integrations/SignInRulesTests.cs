using System.Security.Cryptography;
using System.Text;
using Linkivi.Accounts.Pages;
using Linkivi.Integrations.Contracts;
using Linkivi.Integrations.SignIn;
using Microsoft.AspNetCore.WebUtilities;

namespace Linkivi.Integration.Tests.Integrations;

/// <summary>The rules of « Se connecter avec … » that need no database (comptes.md, rules 19 to 21; administration.md, rule 17; ADR 0035).</summary>
public class SignInRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 10, 0, 0, TimeSpan.Zero);

    private static readonly string[] Google = ["https://accounts.google.com", "accounts.google.com"];

    [Fact]
    public void An_identity_token_for_this_client_this_nonce_and_now_is_read()
    {
        var claims = IdToken.Read(Token(), "g-id", "n-1", Google, Now);

        Assert.Equal("1077", IdToken.Text(claims!.Value, "sub"));
        Assert.True(IdToken.Flag(claims.Value, "email_verified"));
    }

    [Theory]
    [InlineData("aud", "\"someone-else\"")]
    [InlineData("nonce", "\"n-2\"")]
    [InlineData("exp", "1765000000")]
    [InlineData("iss", "\"https://evil.test\"")]
    [InlineData("sub", "null")]
    public void An_identity_token_for_another_client_nonce_moment_or_issuer_is_refused(string claim, string value)
    {
        Assert.Null(IdToken.Read(Token((claim, value)), "g-id", "n-1", Google, Now));
    }

    [Fact]
    public void A_token_just_expired_is_still_read_within_the_clock_skew_and_an_audience_list_counts()
    {
        var expiry = Now.AddMinutes(-4).ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture);

        Assert.NotNull(IdToken.Read(Token(("exp", expiry), ("aud", "[\"other\",\"g-id\"]")), "g-id", "n-1", Google, Now));
        Assert.Null(IdToken.Read("not-a-token", "g-id", "n-1", Google, Now));
    }

    [Fact]
    public void Microsofts_issuer_is_that_of_the_persons_tenant()
    {
        var tenant = "72f988bf-86f1-41af-91ab-2d7cd011db47";
        string[] microsoft = ["https://login.microsoftonline.com/{tid}/v2.0"];

        Assert.NotNull(IdToken.Read(Token(("iss", $"\"https://login.microsoftonline.com/{tenant}/v2.0\""), ("tid", $"\"{tenant}\"")), "g-id", "n-1", microsoft, Now));
        Assert.Null(IdToken.Read(Token(("iss", $"\"https://login.microsoftonline.com/{tenant}/v2.0\""), ("tid", "\"other\"")), "g-id", "n-1", microsoft, Now));
    }

    [Fact]
    public void Apples_verified_flag_may_be_a_string()
    {
        var claims = IdToken.Read(Token(("email_verified", "\"true\"")), "g-id", "n-1", Google, Now)!.Value;

        Assert.True(IdToken.Flag(claims, "email_verified"));
        Assert.False(IdToken.Flag(IdToken.Read(Token(("email_verified", "\"false\"")), "g-id", "n-1", Google, Now)!.Value, "email_verified"));
    }

    [Fact]
    public void The_buttons_come_Microsoft_Google_Apple_then_the_others_by_name()
    {
        string[] keys = ["slack", "github", "apple", "linkedin", "google", "facebook", "microsoft", "gitlab"];

        var sorted = SignInOrder.Sort(keys, k => k, k => k);

        Assert.Equal(["microsoft", "google", "apple", "facebook", "github", "gitlab", "linkedin", "slack"], sorted);
    }

    [Fact]
    public void Up_to_four_providers_get_a_large_button_each_beyond_the_others_go_in_the_grid()
    {
        var four = Providers("microsoft", "google", "github", "slack");
        var nine = Providers("microsoft", "google", "apple", "facebook", "github", "gitlab", "linkedin", "slack");

        var (largeFour, gridFour) = ProviderButtonLayout.Split([.. four, new SignInProvider("apple", "Apple", IsOn: false)]);
        var (largeNine, gridNine) = ProviderButtonLayout.Split(nine);
        var (largeNone, gridNone) = ProviderButtonLayout.Split([]);

        Assert.Equal(4, largeFour.Count);
        Assert.Empty(gridFour);
        Assert.Equal(["microsoft", "google", "apple"], largeNine.Select(p => p.Key));
        Assert.Equal(["facebook", "github", "gitlab", "linkedin", "slack"], gridNine.Select(p => p.Key));
        Assert.Empty(largeNone.Concat(gridNone));
    }

    [Fact]
    public void Every_shipped_sign_in_provider_has_a_recipe_from_its_documentation()
    {
        Assert.Equal(["apple", "facebook", "github", "gitlab", "google", "linkedin", "microsoft", "slack"], SignInRecipe.Shipped.Keys.Order());
        Assert.True(SignInRecipe.Shipped["apple"].FormPost);
        Assert.All(SignInRecipe.Shipped.Values.Where(r => r.Source == IdentitySource.IdToken), r => Assert.NotEmpty(r.Issuers));
    }

    internal static string Token(params (string Claim, string Json)[] changes)
    {
        var claims = new Dictionary<string, string>
        {
            ["iss"] = "\"https://accounts.google.com\"",
            ["aud"] = "\"g-id\"",
            ["sub"] = "\"1077\"",
            ["nonce"] = "\"n-1\"",
            ["exp"] = Now.AddMinutes(10).ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["email"] = "\"claire.martin@horizon-sa.test\"",
            ["email_verified"] = "true",
            ["name"] = "\"Claire Martin\"",
        };
        foreach (var (claim, json) in changes)
        {
            claims[claim] = json;
        }

        var payload = "{" + string.Join(',', claims.Where(c => c.Value != "null").Select(c => $"\"{c.Key}\":{c.Value}")) + "}";
        return $"{Encode("{\"alg\":\"RS256\"}")}.{Encode(payload)}.{Base64UrlTextEncoder.Encode(RandomNumberGenerator.GetBytes(16))}";
    }

    private static string Encode(string json) => Base64UrlTextEncoder.Encode(Encoding.UTF8.GetBytes(json));

    private static List<SignInProvider> Providers(params string[] keys) => [.. keys.Select(k => new SignInProvider(k, k, IsOn: true))];
}
