using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Linkivi.Modularity;

public static class ModuleDatabases
{
    /// <summary>
    /// Registers a module's database context on the shared PostgreSQL data source,
    /// with its tables and its migrations history in the module's schema.
    /// </summary>
    public static IServiceCollection AddModuleDbContext<TContext>(this IServiceCollection services)
        where TContext : DbContext, IModuleSchema
    {
        SchemaName.EnsureValid(TContext.Schema);
        if (services.Any(d => d.ImplementationInstance is ModuleDatabase other && other.Schema == TContext.Schema))
        {
            throw new InvalidOperationException($"Schema '{TContext.Schema}' is already used by another module.");
        }

        services.AddDbContext<TContext>((provider, options) => options
            .UseNpgsql(
                provider.GetRequiredService<NpgsqlDataSource>(),
                npgsql => npgsql.MigrationsHistoryTable(SchemaName.MigrationsHistoryTable, TContext.Schema))
            .UseSnakeCaseNamingConvention());
        services.AddSingleton(new ModuleDatabase(typeof(TContext), TContext.Schema));
        services.AddScoped<IOrganizationDataEraser, ModuleDataEraser<TContext>>();
        return services;
    }

    /// <summary>
    /// Applies the pending migrations of every registered module, one schema after the other.
    /// </summary>
    public static async Task MigrateModulesAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        await using var scope = services.CreateAsyncScope();
        foreach (var database in scope.ServiceProvider.GetServices<ModuleDatabase>())
        {
            var context = (DbContext)scope.ServiceProvider.GetRequiredService(database.ContextType);
            ModuleModel.EnsureOwnSchema(context.Model, database.Schema);
            await context.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}

public sealed record ModuleDatabase(Type ContextType, string Schema);
