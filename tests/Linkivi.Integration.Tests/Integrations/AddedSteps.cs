using Linkivi.Integration.Tests.Accounts;
using Linkivi.Integrations;
using Linkivi.Integrations.Added;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Integrations.IntegrationSteps;

namespace Linkivi.Integration.Tests.Integrations;

/// <summary>« Ajouter un fournisseur » as the team does it in the console (administration.md, rule 17), with the fake providers.</summary>
internal static class AddedSteps
{
    private const string Page = "/console/integrations";

    /// <summary>The fields of an OpenID Connect directory; others replace them by name.</summary>
    public static (string Key, string Value)[] Directory(params (string Key, string Value)[] changes)
    {
        (string Key, string Value)[] fields =
        [
            ("Name", "Annuaire Horizon SA"), ("Protocol", "OpenIdConnect"), ("Discovery", "https://sso.horizon-sa.test/.well-known/openid-configuration"),
            ("ClientId", "linkivi-prod"), ("Secret", "s3cret"),
        ];
        return [.. fields.Where(f => changes.All(c => c.Key != f.Key)), .. changes];
    }

    /// <summary>« Tester », « Ajouter » / « Enregistrer » or « Annuler » in the window of <paramref name="key"/> (« new » for a new provider). The secret is
    /// not typed again for « Ajouter »: a new one would ask for a new test.</summary>
    public static async Task<HttpResponseMessage> AddAsync(HttpClient team, string key, string action, (string Key, string Value)[] fields, byte[]? logo = null)
    {
        var path = $"{Page}?add={key}";
        var token = await AccountsHost.FormTokenAsync(team, path);
        using var form = new MultipartFormDataContent
        {
            { new StringContent("add"), "_handler" },
            { new StringContent(token), "__RequestVerificationToken" },
            { new StringContent(action), "Do" },
        };
        foreach (var (name, value) in action == "save" ? fields.Where(f => f.Key != "Secret") : fields)
        {
            form.Add(new StringContent(value), name);
        }

        if (logo is not null)
        {
            form.Add(new ByteArrayContent(logo), "Logo", "logo.svg");
        }

        return await team.PostAsync(new Uri(path, UriKind.Relative), form, TestContext.Current.CancellationToken);
    }

    /// <summary>« Tester », then the test sign-in at the fake provider as <paramref name="email"/>; returns where it lands in the console.</summary>
    public static async Task<string> TestAsync(HttpClient team, string key, (string Key, string Value)[] fields, string email = Team, bool verified = true)
    {
        using var tested = await AddAsync(team, key, "test", fields);
        var start = Where(tested);
        if (!start.Contains("test=true", StringComparison.Ordinal))
        {
            return start;
        }

        using var fake = await team.GetAsync(new Uri(start, UriKind.Relative), TestContext.Current.CancellationToken);
        var page = Where(fake);
        if (!page.Contains("/fake?", StringComparison.Ordinal))
        {
            return page;
        }

        var provider = page.Split('/')[3];
        var state = QueryHelpers.ParseQuery(new Uri("http://x" + page).Query)["state"].ToString();
        using var allow = await team.GetAsync(new Uri($"/login/provider/{provider}/fake/allow?state={Uri.EscapeDataString(state)}&email={Uri.EscapeDataString(email)}"
            + (verified ? "&verified=true" : ""), UriKind.Relative), TestContext.Current.CancellationToken);
        using var back = await team.GetAsync(new Uri(Where(allow), UriKind.Relative), TestContext.Current.CancellationToken);
        return Where(back);
    }

    public static async Task<AddedProvider?> AddedAsync(AccountsHost host, string key)
    {
        await using var scope = host.Request();
        return await scope.ServiceProvider.GetRequiredService<IntegrationsDbContext>().AddedProviders.AsNoTracking()
            .SingleOrDefaultAsync(a => a.Key == key, TestContext.Current.CancellationToken);
    }
}
