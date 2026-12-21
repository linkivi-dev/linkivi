using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Linkivi.Immich;

/// <summary>Lets <c>dotnet ef migrations add</c> build the context without a database.</summary>
internal sealed class DesignTimeFactory : IDesignTimeDbContextFactory<ImmichDbContext>
{
    public ImmichDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<ImmichDbContext>()
            .UseNpgsql("Host=design-time", n => n.MigrationsHistoryTable(SchemaName.MigrationsHistoryTable, ImmichDbContext.Schema))
            .UseSnakeCaseNamingConvention()
            .Options,
            new CurrentOrganization());
}
