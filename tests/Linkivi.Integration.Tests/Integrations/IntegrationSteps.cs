using Linkivi.Integration.Tests.Accounts;
using Linkivi.Integrations;
using Linkivi.Integrations.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Linkivi.Integration.Tests.Integrations;

/// <summary>What the integration tests do again and again: a host with the Linkivi team, the window of a provider posted, the rows read back.</summary>
internal static class IntegrationSteps
{
    public const string Team = "equipe@linkivi.test";

    public const string Page = "/console/integrations";

    public static AccountsHost TeamHost(string connectionString, params (string Key, string Value)[] settings) => new(connectionString,
        [("Platform:SuperAdmin:Email", Team), ("Platform:SuperAdmin:Password", "horizon-2026"), ("Platform:SuperAdmin:Name", "Équipe Linkivi"), .. settings]);

    /// <summary>« Tester » or « Enregistrer » in the window of a provider, with its fields; the switches are on unless given.</summary>
    public static Task<HttpResponseMessage> PlugAsync(HttpClient team, string key, string action, params (string Key, string Value)[] fields) =>
        PlugAsync(team, $"{Page}?plug={key}", key, action, fields);

    /// <summary>The same, with the anti-forgery token of another page: for someone who may not open the console.</summary>
    public static async Task<HttpResponseMessage> PlugAsync(HttpClient client, string tokenPage, string key, string action, params (string Key, string Value)[] fields)
    {
        var path = $"{Page}?plug={key}";
        var token = await AccountsHost.FormTokenAsync(client, tokenPage);
        using var form = new MultipartFormDataContent
        {
            { new StringContent("plug"), "_handler" },
            { new StringContent(token), "__RequestVerificationToken" },
            { new StringContent(action), "Do" },
        };
        var all = fields.Any(f => f.Key is "SignIn" or "Apps") ? fields : [.. fields, ("SignIn", "on"), ("Apps", "on")];
        foreach (var (name, value) in all.Where(f => f.Value is not null))
        {
            if (name == "KeyFile")
            {
                form.Add(new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes(value)), name, "AuthKey_7QX4M2B9TA.p8");
            }
            else
            {
                form.Add(new StringContent(value), name);
            }
        }

        return await client.PostAsync(new Uri(path, UriKind.Relative), form, TestContext.Current.CancellationToken);
    }

    public static async Task<T> ReadAsync<T>(AccountsHost host, Func<IIntegrations, Task<T>> read)
    {
        await using var scope = host.Request();
        return await read(scope.ServiceProvider.GetRequiredService<IIntegrations>());
    }

    public static async Task<(PluggedProvider? Row, List<ProviderEvent> Events)> RowAsync(AccountsHost host, string key)
    {
        await using var scope = host.Request();
        var db = scope.ServiceProvider.GetRequiredService<IntegrationsDbContext>();
        return (await db.Providers.AsNoTracking().SingleOrDefaultAsync(p => p.Key == key, TestContext.Current.CancellationToken),
            await db.Events.AsNoTracking().Where(e => e.ProviderKey == key).OrderBy(e => e.At).ThenBy(e => e.Id).ToListAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>Where a redirect goes, as a path: the pages give an absolute address, the endpoints a relative one.</summary>
    public static string Where(HttpResponseMessage response) =>
        response.Headers.Location is { IsAbsoluteUri: true } absolute ? absolute.PathAndQuery : response.Headers.Location?.OriginalString ?? "";
}
