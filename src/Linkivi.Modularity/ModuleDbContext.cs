using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Modularity;

/// <summary>
/// Base class of a module's database context: every table goes to the module's own schema, and
/// entities that belong to an organization are only seen and written within the current one.
/// </summary>
public abstract class ModuleDbContext<TSelf>(DbContextOptions<TSelf> options, ICurrentOrganization currentOrganization)
    : DbContext(options)
    where TSelf : ModuleDbContext<TSelf>, IModuleSchema
{
    /// <summary>Read by the organization filter on every query.</summary>
    protected Guid? CurrentOrganizationId => currentOrganization.OrganizationId;

    protected sealed override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(TSelf.Schema);
        ConfigureModel(modelBuilder);
        FilterByOrganization(modelBuilder);
        ModuleModel.EnsureOwnSchema(modelBuilder.Model, TSelf.Schema);
    }

    /// <summary>Describes the module's entities. Tables stay in the module's schema.</summary>
    protected virtual void ConfigureModel(ModelBuilder modelBuilder)
    {
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StampOrganization();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        StampOrganization();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void FilterByOrganization(ModelBuilder modelBuilder)
    {
        var owned = modelBuilder.Model.GetEntityTypes()
            .Where(e => e.BaseType is null && typeof(IOrganizationOwned).IsAssignableFrom(e.ClrType))
            .ToList();
        foreach (var entity in owned)
        {
            var row = Expression.Parameter(entity.ClrType, "row");
            var rowOrganization = Expression.Convert(
                Expression.Property(row, nameof(IOrganizationOwned.OrganizationId)), typeof(Guid?));
            var current = Expression.Property(Expression.Constant(this), nameof(CurrentOrganizationId));
            entity.SetQueryFilter(Expression.Lambda(Expression.Equal(rowOrganization, current), row));
        }
    }

    /// <summary>
    /// New rows get the current organization. Within an organization, no row of another one can be
    /// added or changed. Without one (sign-up, server work), the code names the organization itself.
    /// </summary>
    private void StampOrganization()
    {
        var current = CurrentOrganizationId;
        foreach (var entry in ChangeTracker.Entries<IOrganizationOwned>().Where(e => e.State is EntityState.Added or EntityState.Modified))
        {
            if (entry.State == EntityState.Added && entry.Entity.OrganizationId == Guid.Empty)
            {
                entry.Entity.OrganizationId = current
                    ?? throw new InvalidOperationException(
                        $"{entry.Entity.GetType().Name} needs an organization, and no organization is current.");
            }

            if (current is { } organization && entry.Entity.OrganizationId != organization)
            {
                throw new InvalidOperationException(
                    $"{entry.Entity.GetType().Name} belongs to another organization than the current one.");
            }
        }
    }
}
