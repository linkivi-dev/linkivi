using System.Net;
using Linkivi.Accounts.Data;
using Linkivi.Integration.Tests.Accounts;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Linkivi.Integration.Tests;

public class ThemeTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Without_a_choice_the_pages_follow_the_device()
    {
        await using var host = new HostFactory(await postgres.CreateDatabaseAsync());

        var page = await host.CreateClient().GetStringAsync(new Uri("/login", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Contains("data-theme=\"system\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_visitor_s_choice_is_remembered_by_the_browser()
    {
        await using var host = new HostFactory(await postgres.CreateDatabaseAsync());
        var client = host.CreateClient();

        var response = await ChooseAsync(client, "/login", "dark", "/login");
        var again = await client.GetStringAsync(new Uri("/login", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("data-theme=\"dark\"", again, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_signed_in_person_s_choice_is_kept_on_the_account_and_follows_them()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync("claire@horizon-sa.test", "Horizon SA");
        var claire = await host.SignedInClientAsync("claire@horizon-sa.test");

        await ChooseAsync(claire, "/", "light", "/");
        var elsewhere = await host.SignedInClientAsync("claire@horizon-sa.test");
        var page = await elsewhere.GetStringAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);

        await using var scope = host.Request();
        var account = await scope.ServiceProvider.GetRequiredService<UserManager<Account>>().FindByEmailAsync("claire@horizon-sa.test");
        Assert.Equal("light", account?.Theme);
        Assert.Contains("data-theme=\"light\"", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("blue")]
    [InlineData("")]
    [InlineData("Dark")]
    public async Task An_unknown_theme_is_refused(string theme)
    {
        await using var host = new HostFactory(await postgres.CreateDatabaseAsync());

        var response = await ChooseAsync(host.CreateClient(), "/login", theme, "/login");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task The_return_address_never_leaves_the_site()
    {
        await using var host = new HostFactory(await postgres.CreateDatabaseAsync());
        var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await ChooseAsync(client, "/login", "dark", "https://example.com/");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
    }

    /// <summary>Posts one of the Appearance choices, as the browser does.</summary>
    private static async Task<HttpResponseMessage> ChooseAsync(HttpClient client, string formPage, string theme, string returnUrl)
    {
        var token = await AccountsHost.FormTokenAsync(client, formPage);
        return await client.PostAsync(new Uri("/theme", UriKind.Relative), new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["theme"] = theme,
            ["returnUrl"] = returnUrl,
        }), TestContext.Current.CancellationToken);
    }
}
