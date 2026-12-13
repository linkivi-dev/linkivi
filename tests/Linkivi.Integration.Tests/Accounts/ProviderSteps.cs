using System.Net;
using Linkivi.Accounts.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Integrations.IntegrationSteps;

namespace Linkivi.Integration.Tests.Accounts;

/// <summary>A sign-in with a fake provider, as the browser does it: Linkivi, the page « Se connecter en tant que … », the way back.</summary>
internal static class ProviderSteps
{
    /// <summary>A host where Google and GitHub are plugged by the server's configuration (rule 16), with the fake providers.</summary>
    public static AccountsHost ProviderHost(string connectionString, params (string Key, string Value)[] settings) => TeamHost(connectionString,
        [("Google:ClientId", "g-id"), ("Google:ClientSecret", "g-secret"), ("Github:ClientId", "gh-id"), ("Github:ClientSecret", "gh-secret"), .. settings]);

    /// <summary>Signs in (or links, from Mon compte) as this person at the fake provider; returns Linkivi's last answer.</summary>
    public static async Task<HttpResponseMessage> SignInWithAsync(
        HttpClient client, string key, string email, bool verified = true, string? name = null, bool link = false, string? subject = null)
    {
        using var start = await client.GetAsync(new Uri($"/login/provider/{key}" + (link ? "?link=true" : ""), UriKind.Relative), Token);
        var fake = Where(start);
        if (!fake.Contains("/fake?", StringComparison.Ordinal))
        {
            return start;
        }

        var state = QueryHelpers.ParseQuery(new Uri("http://x" + fake).Query)["state"].ToString();
        var allow = $"/login/provider/{key}/fake/allow?state={Uri.EscapeDataString(state)}&email={Uri.EscapeDataString(email)}"
            + $"&name={Uri.EscapeDataString(name ?? "Claire Martin")}" + (verified ? "&verified=true" : "") + (subject is null ? "" : $"&subject={subject}");
        using var back = await client.GetAsync(new Uri(allow, UriKind.Relative), Token);
        Assert.Equal(HttpStatusCode.Redirect, back.StatusCode);
        return await client.GetAsync(new Uri(Where(back), UriKind.Relative), Token);
    }

    /// <summary>« Créer mon espace » on « Nom de votre entreprise ».</summary>
    public static Task<HttpResponseMessage> CreateSpaceAsync(HttpClient client, string organization, string email, string name = "Claire Martin") =>
        Organizations.OrganizationSteps.PostAsync(client, "/signup/provider", "provider-signup",
            ("Input.OrganizationName", organization), ("Input.DisplayName", name), ("Input.Email", email), ("Input.TimeZone", "Europe/Zurich"));

    public static async Task<Account?> AccountAsync(AccountsHost host, string email)
    {
        await using var scope = host.Request();
        return await scope.ServiceProvider.GetRequiredService<UserManager<Account>>().FindByEmailAsync(email);
    }

    public static async Task<IList<UserLoginInfo>> LoginsAsync(AccountsHost host, string email)
    {
        await using var scope = host.Request();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<Account>>();
        return await users.GetLoginsAsync((await users.FindByEmailAsync(email))!);
    }

    public static async Task<bool> HasPasswordAsync(AccountsHost host, string email)
    {
        await using var scope = host.Request();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<Account>>();
        return await users.HasPasswordAsync((await users.FindByEmailAsync(email))!);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;
}
