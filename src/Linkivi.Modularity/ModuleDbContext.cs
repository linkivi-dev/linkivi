using Microsoft.EntityFrameworkCore;

namespace Linkivi.Modularity;

/// <summary>
/// Base class of a module's database context: every table goes to the module's own schema.
/// </summary>
public abstract class ModuleDbContext<TSelf>(DbContextOptions<TSelf> options) : DbContext(options)
    where TSelf : ModuleDbContext<TSelf>, IModuleSchema
{
    protected sealed override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(TSelf.Schema);
        ConfigureModel(modelBuilder);

        var strays = modelBuilder.Model.GetEntityTypes()
            .Where(entity => entity.GetTableName() is not null && entity.GetSchema() != TSelf.Schema)
            .Select(entity => $"{entity.GetSchema()}.{entity.GetTableName()}")
            .ToList();
        if (strays.Count > 0)
        {
            throw new InvalidOperationException(
                $"Module schema '{TSelf.Schema}' cannot own tables in another schema: {string.Join(", ", strays)}.");
        }
    }

    /// <summary>Describes the module's entities. Tables stay in the module's schema.</summary>
    protected virtual void ConfigureModel(ModelBuilder modelBuilder)
    {
    }
}
