using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Linkivi.Notifications.Settings;

/// <summary>The platform's e-mail settings (ADR 0040): no row belongs to an organization.</summary>
internal sealed class NotificationsDbContext(DbContextOptions<NotificationsDbContext> options, ICurrentOrganization currentOrganization)
    : ModuleDbContext<NotificationsDbContext>(options, currentOrganization), IModuleSchema
{
    public static string Schema => "notifications";

    public DbSet<EmailSettingsRow> EmailSettings => Set<EmailSettingsRow>();

    public DbSet<EmailLogRow> EmailLog => Set<EmailLogRow>();

    protected override void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<EmailSettingsRow>(row =>
        {
            row.ToTable("email_settings");
            row.HasKey(r => r.Id);
            row.Property(r => r.Id).ValueGeneratedNever();
            row.Property(r => r.Host).HasMaxLength(EmailSettingsRow.HostMaxLength);
            row.Property(r => r.UserName).HasMaxLength(EmailSettingsRow.TextMaxLength);
            row.Property(r => r.From).HasMaxLength(EmailSettingsRow.TextMaxLength);
            row.Property(r => r.SavedBy).HasMaxLength(EmailSettingsRow.TextMaxLength);
        });
        modelBuilder.Entity<EmailLogRow>(row =>
        {
            row.ToTable("email_log");
            row.Property(r => r.Id).ValueGeneratedNever();
            row.Property(r => r.Trouble).HasConversion<string>().HasMaxLength(16);
            row.HasIndex(r => r.At);
        });
    }
}

/// <summary>Lets <c>dotnet ef migrations add</c> build the context without a database.</summary>
internal sealed class DesignTimeFactory : IDesignTimeDbContextFactory<NotificationsDbContext>
{
    public NotificationsDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<NotificationsDbContext>()
            .UseNpgsql("Host=design-time", n => n.MigrationsHistoryTable(SchemaName.MigrationsHistoryTable, NotificationsDbContext.Schema))
            .UseSnakeCaseNamingConvention()
            .Options,
            new CurrentOrganization());
}
