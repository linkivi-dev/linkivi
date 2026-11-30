using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Linkivi.Modularity;

public static class ModuleModel
{
    /// <summary>Refuses a model that puts a table outside the module's schema.</summary>
    public static void EnsureOwnSchema(IReadOnlyModel model, string schema)
    {
        ArgumentNullException.ThrowIfNull(model);
        var strays = model.GetEntityTypes()
            .Where(entity => entity.GetTableName() is not null && entity.GetSchema() != schema)
            .Select(entity => $"{entity.GetSchema()}.{entity.GetTableName()}")
            .ToList();
        if (strays.Count > 0)
        {
            throw new InvalidOperationException(
                $"Module schema '{schema}' cannot own tables in another schema: {string.Join(", ", strays)}.");
        }
    }
}
