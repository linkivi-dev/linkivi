using Microsoft.EntityFrameworkCore;

namespace Linkivi.Modularity;

/// <summary>
/// Base class of a module's database context: every table goes to the module's own schema.
/// </summary>
public abstract class ModuleDbContext<TSelf>(DbContextOptions<TSelf> options) : DbContext(options)
    where TSelf : ModuleDbContext<TSelf>, IModuleSchema
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(TSelf.Schema);
        base.OnModelCreating(modelBuilder);
    }
}
