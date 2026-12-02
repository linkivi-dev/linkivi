using System.Net;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Modularity;
using Linkivi.Organizations;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Linkivi.Integration.Tests.Organizations;

/// <summary>What the organization tests do again and again: post a page form, set up data, read it back.</summary>
internal static class OrganizationSteps
{
    /// <summary>Posts a form of the page as the browser does, with the page's anti-forgery token.</summary>
    public static async Task<HttpResponseMessage> PostAsync(HttpClient client, string path, string handler, params (string Key, string Value)[] fields)
    {
        var token = await AccountsHost.FormTokenAsync(client, path);
        var form = new List<KeyValuePair<string, string>> { new("_handler", handler), new("__RequestVerificationToken", token) };
        form.AddRange(fields.Select(f => new KeyValuePair<string, string>(f.Key, f.Value)));
        return await client.PostAsync(new Uri(path, UriKind.Relative), new FormUrlEncodedContent(form), TestContext.Current.CancellationToken);
    }

    public static async Task<MembershipSummary?> MembershipOfAsync(AccountsHost host, Guid account)
    {
        await using var scope = host.Request();
        return await scope.ServiceProvider.GetRequiredService<IOrganizationDirectory>().MembershipAsync(account, TestContext.Current.CancellationToken);
    }

    /// <summary>A verified account that belongs to no organization, as an invited person may have.</summary>
    public static async Task<Guid> LoneAccountAsync(AccountsHost host, string email)
    {
        var account = await host.VerifiedAccountAsync(email, "Ailleurs");
        await LeaveAsync(host, account);
        return account;
    }

    public static async Task<string> TextAsync(HttpResponseMessage response) =>
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

    public static async Task<Guid> OrganizationOfAsync(AccountsHost host, Guid account)
    {
        await using var scope = host.Request();
        return (await scope.ServiceProvider.GetRequiredService<IOrganizationDirectory>().MembershipAsync(account, TestContext.Current.CancellationToken))!.OrganizationId;
    }

    /// <summary>Makes the account a member of the organization; it leaves the one it had, an account having one at most.</summary>
    public static async Task<Guid> AddMemberAsync(AccountsHost host, Guid organization, Guid account, MemberRole role, params Guid[] zones)
    {
        await LeaveAsync(host, account);
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(organization);
        var db = scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>();
        var membership = new Membership
        {
            Id = Guid.CreateVersion7(),
            AccountId = account,
            Role = role,
            CreatedAt = DateTimeOffset.UtcNow,
            AllZones = zones.Length == 0,
            ZoneIds = [.. zones],
        };
        db.Memberships.Add(membership);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return membership.Id;
    }

    private static async Task LeaveAsync(AccountsHost host, Guid account)
    {
        await using var scope = host.Request();
        await scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>().Memberships.IgnoreQueryFilters()
            .Where(m => m.AccountId == account).ExecuteDeleteAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Reads or changes the data of one organization, as its pages would.</summary>
    public static async Task<T> InAsync<T>(AccountsHost host, Guid organization, Func<OrganizationsDbContext, Task<T>> work)
    {
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(organization);
        return await work(scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>());
    }

    /// <summary>A page as the browser shows it, entities decoded.</summary>
    public static async Task<string> PageAsync(HttpClient client, string path) =>
        WebUtility.HtmlDecode(await client.GetStringAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken));

    public static async Task<OrganizationsDbContext> ContextOfAsync(AsyncServiceScope scope, AccountsHost host, Guid account)
    {
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(await OrganizationOfAsync(host, account));
        return scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>();
    }

    public static async Task<Guid> AddZoneAsync(AccountsHost host, Guid organization, string name)
    {
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(organization);
        var db = scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>();
        var zone = new Zone { Id = Guid.CreateVersion7(), Name = name, NormalizedName = name.ToUpperInvariant() };
        db.Zones.Add(zone);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return zone.Id;
    }

    public static async Task<List<string>> ZoneNamesAsync(AccountsHost host, Guid account)
    {
        await using var scope = host.Request();
        var db = await ContextOfAsync(scope, host, account);
        return await db.Zones.OrderBy(z => z.Name).Select(z => z.Name).ToListAsync(TestContext.Current.CancellationToken);
    }

    public static async Task<Guid> ZoneIdAsync(AccountsHost host, Guid account, string name)
    {
        await using var scope = host.Request();
        var db = await ContextOfAsync(scope, host, account);
        return await db.Zones.Where(z => z.Name == name).Select(z => z.Id).SingleAsync(TestContext.Current.CancellationToken);
    }

    public static async Task<(string Name, string TimeZone, int Seconds)> SettingsAsync(AccountsHost host, Guid account)
    {
        await using var scope = host.Request();
        var db = await ContextOfAsync(scope, host, account);
        var organization = await db.Organizations.SingleAsync(TestContext.Current.CancellationToken);
        return (organization.Name, organization.TimeZone, organization.DefaultContentSeconds);
    }
}
