using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Linkivi.Integrations;

/// <summary>Lets <c>dotnet ef migrations add</c> build the context without a database.</summary>
internal sealed class DesignTimeFactory : IDesignTimeDbContextFactory<IntegrationsDbContext>
{
    public IntegrationsDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<IntegrationsDbContext>()
            .UseNpgsql("Host=design-time", n => n.MigrationsHistoryTable(SchemaName.MigrationsHistoryTable, IntegrationsDbContext.Schema))
            .UseSnakeCaseNamingConvention()
            .Options,
            new CurrentOrganization());
}
