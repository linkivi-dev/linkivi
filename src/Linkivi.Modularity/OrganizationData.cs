using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Linkivi.Modularity;

/// <summary>
/// Erases everything a module keeps for one organization, once its data is no longer kept (facturation.md, rule 4; ADR 0033).
/// Every module database gets one; a module that keeps files elsewhere adds its own.
/// </summary>
public interface IOrganizationDataEraser
{
    Task EraseAsync(Guid organizationId, CancellationToken cancellationToken = default);
}

/// <summary>Deletes the rows of every table of the module that belong to the organization, children before their parents.</summary>
internal sealed class ModuleDataEraser<TContext>(TContext db) : IOrganizationDataEraser
    where TContext : DbContext
{
    public async Task EraseAsync(Guid organizationId, CancellationToken cancellationToken = default)
    {
        var left = db.Model.GetEntityTypes()
            .Where(e => e.BaseType is null && !e.IsOwned() && typeof(IOrganizationOwned).IsAssignableFrom(e.ClrType))
            .ToList();
        while (left.Count > 0)
        {
            var erasable = left.Where(e => !left.Any(other => other != e && References(other, e))).ToList();
            if (erasable.Count == 0)
            {
                erasable = left;
            }

            foreach (var entity in erasable)
            {
                await EraseAsync(entity, organizationId, cancellationToken).ConfigureAwait(false);
                left.Remove(entity);
            }
        }
    }

    private static bool References(IEntityType child, IEntityType parent) =>
        child.GetForeignKeys().Any(k => k.PrincipalEntityType == parent);

    private async Task EraseAsync(IEntityType entity, Guid organizationId, CancellationToken cancellationToken)
    {
        var table = StoreObjectIdentifier.Table(entity.GetTableName()!, entity.GetSchema());
        var column = entity.FindProperty(nameof(IOrganizationOwned.OrganizationId))!.GetColumnName(table)!;
#pragma warning disable EF1002 // Names come from the model, never from a person; the value is a parameter.
        await db.Database.ExecuteSqlRawAsync(
            $"DELETE FROM \"{table.Schema}\".\"{table.Name}\" WHERE \"{column}\" = {{0}}", [organizationId], cancellationToken).ConfigureAwait(false);
#pragma warning restore EF1002
    }
}
