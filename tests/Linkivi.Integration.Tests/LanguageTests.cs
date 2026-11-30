using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Linkivi.Integration.Tests;

public class LanguageTests(PostgresFixture postgres)
{
    private const string English = "<h1>Sign in</h1>";
    private const string French = "<h1>Se connecter</h1>";

    [Theory]
    [InlineData(null, English)]
    [InlineData("fr-CH,fr;q=0.9", French)]
    [InlineData("de-CH,de;q=0.9", English)]
    public async Task Without_a_choice_the_browser_language_is_used_or_english(string? acceptLanguage, string expected)
    {
        await using var host = new HostFactory(await postgres.CreateDatabaseAsync());
        var client = host.CreateClient();
        if (acceptLanguage is not null)
        {
            client.DefaultRequestHeaders.Add("Accept-Language", acceptLanguage);
        }

        var page = await client.GetStringAsync(new Uri("/login", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Contains(expected, page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_chosen_language_wins_over_the_browser_and_is_remembered()
    {
        await using var host = new HostFactory(await postgres.CreateDatabaseAsync());
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Add("Accept-Language", "en");

        var page = await (await ChooseAsync(client, "fr", "/login")).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var again = await client.GetStringAsync(new Uri("/login", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Contains(French, page, StringComparison.Ordinal);
        Assert.Contains(French, again, StringComparison.Ordinal);
        Assert.Contains("lang=\"fr\"", again, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_unknown_language_is_refused()
    {
        await using var host = new HostFactory(await postgres.CreateDatabaseAsync());

        var response = await ChooseAsync(host.CreateClient(), "de", "/login");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("https://example.com/")]
    [InlineData("//example.com/")]
    [InlineData("/\\example.com/")]
    [InlineData("/\t/example.com")]
    [InlineData("/a\r\nX:1")]
    public async Task The_return_address_never_leaves_the_site(string returnUrl)
    {
        await using var host = new HostFactory(await postgres.CreateDatabaseAsync());
        var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await ChooseAsync(client, "fr", returnUrl);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task The_language_list_needs_the_form_of_the_site()
    {
        await using var host = new HostFactory(await postgres.CreateDatabaseAsync());

        var response = await host.CreateClient().PostAsync(new Uri("/culture", UriKind.Relative), new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["culture"] = "fr",
        }), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>Posts the language list of the sign-in page, as the browser does.</summary>
    private static async Task<HttpResponseMessage> ChooseAsync(HttpClient client, string culture, string returnUrl)
    {
        var token = await Accounts.AccountsHost.FormTokenAsync(client, "/login");
        return await client.PostAsync(new Uri("/culture", UriKind.Relative), new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["culture"] = culture,
            ["returnUrl"] = returnUrl,
        }), TestContext.Current.CancellationToken);
    }
}
