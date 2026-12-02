using System.Net;
using Linkivi.Organizations.Contracts;

namespace Linkivi.Integration.Tests.Accounts;

public class SessionTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Signing_out_needs_the_form_of_the_site()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync("claire@horizon-sa.test", "Horizon SA");
        var client = await host.SignedInClientAsync("claire@horizon-sa.test");

        var forged = await client.PostAsync(new Uri("/logout", UriKind.Relative), new FormUrlEncodedContent([]), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task An_old_organization_cookie_never_opens_another_organization()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync("claire@horizon-sa.test", "Horizon SA");
        var paul = await host.VerifiedAccountAsync("paul@atlas.test", "Atlas");
        var client = await host.SignedInClientAsync("claire@horizon-sa.test");
        var atlas = await OrganizationOfAsync(host, paul);

        var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/", UriKind.Relative));
        request.Headers.Add("Cookie", $"linkivi.organization={atlas}");
        var home = await (await client.SendAsync(request, TestContext.Current.CancellationToken)).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Contains("Horizon SA", home, StringComparison.Ordinal);
        Assert.DoesNotContain("Atlas", home, StringComparison.Ordinal);
    }

    private static async Task<Guid> OrganizationOfAsync(AccountsHost host, Guid account)
    {
        await using var scope = host.Request();
        var directory = (IOrganizationDirectory)scope.ServiceProvider.GetService(typeof(IOrganizationDirectory))!;
        return (await directory.MembershipAsync(account))!.OrganizationId;
    }
}
