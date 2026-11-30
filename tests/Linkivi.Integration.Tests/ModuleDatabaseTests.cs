using Linkivi.Integration.Tests.SampleModule;
using Linkivi.Modularity;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Linkivi.Integration.Tests;

public class ModuleDatabaseTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Migrations_create_the_module_tables_in_its_own_schema()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var provider = Services(connectionString);

        await provider.MigrateModulesAsync(TestContext.Current.CancellationToken);

        var tables = await TablesAsync(connectionString);
        Assert.Equal(["sample.__ef_migrations_history", "sample.sample_notes"], tables);
    }

    [Fact]
    public async Task Migrating_twice_changes_nothing()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var provider = Services(connectionString);

        await provider.MigrateModulesAsync(TestContext.Current.CancellationToken);
        await provider.MigrateModulesAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1L, await ScalarAsync(connectionString, "SELECT count(*) FROM sample.__ef_migrations_history"));
    }

    [Fact]
    public async Task A_module_context_reads_and_writes_its_tables()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var provider = Services(connectionString);
        await provider.MigrateModulesAsync(TestContext.Current.CancellationToken);

        await using (var scope = provider.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<SampleDbContext>();
            context.SampleNotes.Add(new SampleNote { Id = Guid.NewGuid(), BodyText = "Accueil" });
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        Assert.Equal("Accueil", await ScalarAsync(connectionString, "SELECT body_text FROM sample.sample_notes"));
    }

    private static ServiceProvider Services(string connectionString)
    {
        var services = new ServiceCollection();
        services.AddNpgsqlDataSource(connectionString);
        services.AddScoped<ICurrentOrganization, CurrentOrganization>();
        services.AddModuleDbContext<SampleDbContext>();
        return services.BuildServiceProvider();
    }

    private static async Task<List<string>> TablesAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT table_schema || '.' || table_name FROM information_schema.tables
            WHERE table_schema NOT IN ('pg_catalog', 'information_schema') ORDER BY 1
            """, connection);
        await using var reader = await command.ExecuteReaderAsync();
        var tables = new List<string>();
        while (await reader.ReadAsync())
        {
            tables.Add(reader.GetString(0));
        }

        return tables;
    }

    private static async Task<object?> ScalarAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return await command.ExecuteScalarAsync();
    }
}
