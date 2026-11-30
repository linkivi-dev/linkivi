using System.Net;

namespace Linkivi.Integration.Tests;

public class HostHealthTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Health_is_ok_when_postgres_answers()
    {
        await using var host = new HostFactory(await postgres.CreateDatabaseAsync());

        var response = await host.CreateClient().GetAsync(new Uri("/health", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Health_fails_when_postgres_is_unreachable()
    {
        await using var host = new HostFactory("Host=127.0.0.1;Port=1;Username=nobody;Timeout=2");
        await using var noMigration = host.WithWebHostBuilder(b => b.UseSetting("Database:MigrateOnStartup", "false"));

        var response = await noMigration.CreateClient().GetAsync(new Uri("/health", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }
}
