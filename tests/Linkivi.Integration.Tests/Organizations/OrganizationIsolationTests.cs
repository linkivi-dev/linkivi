using Linkivi.Accounts;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Modularity;
using Linkivi.Organizations;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Linkivi.Integration.Tests.Organizations;

public class OrganizationIsolationTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Each_organization_gets_its_default_zone_and_one_owner()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AccountsHost(connectionString);
        var (horizon, atlas) = await TwoOrganizationsAsync(host);

        Assert.Equal(1L, await ScalarAsync(connectionString, $"SELECT count(*) FROM organizations.zones WHERE organization_id = '{horizon}' AND is_default"));
        Assert.Equal("Défaut", await ScalarAsync(connectionString, $"SELECT name FROM organizations.zones WHERE organization_id = '{atlas}'"));
        Assert.Equal(1L, await ScalarAsync(connectionString, $"SELECT count(*) FROM organizations.memberships WHERE organization_id = '{atlas}' AND role = 'Owner'"));
    }

    [Fact]
    public async Task A_module_only_reads_the_rows_of_the_current_organization()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AccountsHost(connectionString);
        var (horizon, atlas) = await TwoOrganizationsAsync(host);

        Assert.Equal([horizon], await VisibleZoneOrganizationsAsync(host, horizon));
        Assert.Equal([atlas], await VisibleZoneOrganizationsAsync(host, atlas));
        Assert.Empty(await VisibleZoneOrganizationsAsync(host, null));
    }

    [Fact]
    public async Task A_module_cannot_write_a_row_of_another_organization()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var (horizon, atlas) = await TwoOrganizationsAsync(host);
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(horizon);
        var db = scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>();

        db.Zones.Add(new Zone { OrganizationId = atlas, Name = "Accueil", NormalizedName = "ACCUEIL" });

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(TestContext.Current.CancellationToken));
        Assert.Contains("another organization", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_new_row_gets_the_current_organization()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AccountsHost(connectionString);
        var (horizon, _) = await TwoOrganizationsAsync(host);
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(horizon);
        var db = scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>();

        db.Zones.Add(new Zone { Name = "Accueil", NormalizedName = "ACCUEIL" });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.Equal(horizon, await ScalarAsync(connectionString, "SELECT organization_id FROM organizations.zones WHERE name = 'Accueil'"));
    }

    [Fact]
    public async Task A_person_sees_every_organization_they_belong_to()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await using var scope = host.Request();
        await scope.ServiceProvider.GetRequiredService<AccountService>()
            .SignUpAsync(SignUpTests.Claire(), TestContext.Current.CancellationToken);
        var (claire, _) = host.LastLinkTo("claire.martin@horizon-sa.test");
        var directory = scope.ServiceProvider.GetRequiredService<IOrganizationDirectory>();
        await directory.CreateWithOwnerAsync(new NewOrganization("Atlas", "Nowhere/Unknown", claire, "en"), TestContext.Current.CancellationToken);

        var memberships = await directory.ListMembershipsAsync(claire, TestContext.Current.CancellationToken);

        Assert.Equal(["Atlas", "Horizon SA"], memberships.Select(m => m.OrganizationName));
    }

    private static async Task<(Guid Horizon, Guid Atlas)> TwoOrganizationsAsync(AccountsHost host)
    {
        await using var scope = host.Request();
        var accounts = scope.ServiceProvider.GetRequiredService<AccountService>();
        await accounts.SignUpAsync(SignUpTests.Claire(), TestContext.Current.CancellationToken);
        await accounts.SignUpAsync(SignUpTests.Claire("paul@atlas.test", "Atlas"), TestContext.Current.CancellationToken);
        var directory = scope.ServiceProvider.GetRequiredService<IOrganizationDirectory>();
        var horizon = (await directory.ListMembershipsAsync(host.LastLinkTo("claire.martin@horizon-sa.test").Account, TestContext.Current.CancellationToken))[0];
        var atlas = (await directory.ListMembershipsAsync(host.LastLinkTo("paul@atlas.test").Account, TestContext.Current.CancellationToken))[0];
        return (horizon.OrganizationId, atlas.OrganizationId);
    }

    /// <summary>The organizations of the zones the module context returns, as seen from <paramref name="current"/>.</summary>
    private static async Task<List<Guid>> VisibleZoneOrganizationsAsync(AccountsHost host, Guid? current)
    {
        await using var scope = host.Request();
        if (current is { } id)
        {
            scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(id);
        }

        return await scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>().Zones
            .Select(z => z.OrganizationId).Distinct().ToListAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<object?> ScalarAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return await command.ExecuteScalarAsync();
    }
}
