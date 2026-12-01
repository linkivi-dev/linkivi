using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Linkivi.Screens;

/// <summary>Lets <c>dotnet ef migrations add</c> build the context without a database.</summary>
internal sealed class DesignTimeFactory : IDesignTimeDbContextFactory<ScreensDbContext>
{
    public ScreensDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<ScreensDbContext>()
            .UseNpgsql("Host=design-time", n => n.MigrationsHistoryTable(SchemaName.MigrationsHistoryTable, ScreensDbContext.Schema))
            .UseSnakeCaseNamingConvention()
            .Options,
            new CurrentOrganization());
}
