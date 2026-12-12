using Npgsql;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(Linkivi.Integration.Tests.PostgresFixture))]

namespace Linkivi.Integration.Tests;

/// <summary>
/// One throw-away PostgreSQL 19 server for the whole test run. Each test gets its own empty
/// database so that tests never see each other's tables.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    public const string Image = "postgres:19";

    /// <summary>Tests run in parallel, each host keeping a connection pool per module context: the default 100 connections are not enough.</summary>
    private readonly PostgreSqlContainer container = new PostgreSqlBuilder(Image).WithCommand("-c", "max_connections=400").Build();

    public async ValueTask InitializeAsync() => await container.StartAsync();

    public async ValueTask DisposeAsync() => await container.DisposeAsync();

    public async Task<string> CreateDatabaseAsync()
    {
        var name = "test_" + Guid.NewGuid().ToString("N");
        await using (var connection = new NpgsqlConnection(container.GetConnectionString()))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"CREATE DATABASE {name}", connection);
            await command.ExecuteNonQueryAsync();
        }

        return new NpgsqlConnectionStringBuilder(container.GetConnectionString()) { Database = name }.ConnectionString;
    }
}
