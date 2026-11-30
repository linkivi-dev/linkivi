using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Linkivi.Media;

/// <summary>Lets <c>dotnet ef migrations add</c> build the context without a database.</summary>
internal sealed class DesignTimeFactory : IDesignTimeDbContextFactory<MediaDbContext>
{
    public MediaDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<MediaDbContext>()
            .UseNpgsql("Host=design-time", n => n.MigrationsHistoryTable(SchemaName.MigrationsHistoryTable, MediaDbContext.Schema))
            .UseSnakeCaseNamingConvention()
            .Options,
            new CurrentOrganization());
}
