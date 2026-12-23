using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Linkivi.Monitoring.Data;

/// <summary>What the watch remembers (ADR 0047): facts of the platform, no row belongs to an organization.</summary>
internal sealed class MonitoringDbContext(DbContextOptions<MonitoringDbContext> options, ICurrentOrganization currentOrganization)
    : ModuleDbContext<MonitoringDbContext>(options, currentOrganization), IModuleSchema
{
    public static string Schema => "monitoring";

    public DbSet<WatchSettings> Settings => Set<WatchSettings>();

    public DbSet<ProblemRow> Problems => Set<ProblemRow>();

    public DbSet<DiskDay> DiskDays => Set<DiskDay>();

    protected override void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<WatchSettings>(row =>
        {
            row.ToTable("settings");
            row.Property(r => r.Id).ValueGeneratedNever();
            row.Property(r => r.Recipients).HasMaxLength(WatchSettings.RecipientsMaxLength);
            row.Property(r => r.Muted).HasMaxLength(200);
        });
        modelBuilder.Entity<ProblemRow>(row =>
        {
            row.ToTable("problems");
            row.Property(r => r.Key).HasConversion<string>().HasMaxLength(32);
            row.Property(r => r.Level).HasConversion<string>().HasMaxLength(8);
            row.Property(r => r.MailedLevel).HasConversion<string>().HasMaxLength(8);
            row.HasIndex(r => r.ResolvedAt);
        });
        modelBuilder.Entity<DiskDay>(row =>
        {
            row.ToTable("disk_days");
            row.HasKey(r => r.Day);
        });
    }
}

/// <summary>Lets <c>dotnet ef migrations add</c> build the context without a database.</summary>
internal sealed class DesignTimeFactory : IDesignTimeDbContextFactory<MonitoringDbContext>
{
    public MonitoringDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<MonitoringDbContext>()
            .UseNpgsql("Host=design-time", n => n.MigrationsHistoryTable(SchemaName.MigrationsHistoryTable, MonitoringDbContext.Schema))
            .UseSnakeCaseNamingConvention()
            .Options,
            new CurrentOrganization());
}
