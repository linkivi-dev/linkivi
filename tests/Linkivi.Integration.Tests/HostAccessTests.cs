using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;

namespace Linkivi.Integration.Tests;

public class HostAccessTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData("/")]
    [InlineData("/account")]
    [InlineData("/organizations")]
    [InlineData("/playlists")]
    [InlineData("/screens")]
    public async Task A_back_office_page_sends_a_visitor_to_sign_in(string path)
    {
        await using var host = new HostFactory(await postgres.CreateDatabaseAsync());
        var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("http://localhost/login?ReturnUrl=", response.Headers.Location?.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/login")]
    [InlineData("/signup")]
    [InlineData("/forgot-password")]
    [InlineData("/health")]
    [InlineData("/player")]
    [InlineData("/player-sw.js")]
    [InlineData("/openapi/player-v1.json")]
    public async Task Sign_in_pages_and_health_are_open_to_visitors(string path)
    {
        await using var host = new HostFactory(await postgres.CreateDatabaseAsync());

        var response = await host.CreateClient().GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Every_module_keeps_its_tables_in_its_own_schema()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new HostFactory(connectionString);
        _ = host.CreateClient();

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(
            "SELECT DISTINCT table_schema FROM information_schema.tables WHERE table_schema NOT IN ('pg_catalog', 'information_schema') ORDER BY 1",
            connection);
        var schemas = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            schemas.Add(reader.GetString(0));
        }

        Assert.Equal(["accounts", "canva", "folders", "google", "immich", "integrations", "media", "monitoring", "notifications", "organizations", "playlists", "screens"], schemas);
    }
}
