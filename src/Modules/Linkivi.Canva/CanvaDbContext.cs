using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Canva;

internal sealed class CanvaDbContext(DbContextOptions<CanvaDbContext> options, ICurrentOrganization currentOrganization)
    : ModuleDbContext<CanvaDbContext>(options, currentOrganization), IModuleSchema
{
    public static string Schema => "canva";

    public DbSet<CanvaAccount> Accounts => Set<CanvaAccount>();

    public DbSet<CanvaExport> Exports => Set<CanvaExport>();

    public DbSet<CheckedDesign> DesignChecks => Set<CheckedDesign>();

    protected override void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CanvaAccount>(account =>
        {
            account.ToTable("accounts");
            account.HasKey(a => a.OrganizationId);
            account.Property(a => a.OrganizationId).ValueGeneratedNever();
            account.Property(a => a.UserId).HasMaxLength(CanvaAccount.IdMaxLength);
            account.Property(a => a.TeamId).HasMaxLength(CanvaAccount.IdMaxLength);
            account.Property(a => a.DisplayName).HasMaxLength(CanvaAccount.NameMaxLength);
        });
        modelBuilder.Entity<CanvaExport>(export =>
        {
            export.ToTable("exports");
            export.Property(e => e.Id).ValueGeneratedNever();
            export.Property(e => e.DesignId).HasMaxLength(CanvaAccount.IdMaxLength);
            export.Property(e => e.Title).HasMaxLength(CanvaExport.TitleMaxLength);
            export.Property(e => e.State).HasConversion<string>().HasMaxLength(16);
            export.Property(e => e.Problem).HasConversion<string>().HasMaxLength(16);
            export.HasIndex(e => e.State);
        });
        modelBuilder.Entity<CheckedDesign>(check =>
        {
            check.ToTable("design_checks");
            check.HasKey(c => new { c.OrganizationId, c.DesignId });
            check.Property(c => c.DesignId).HasMaxLength(CanvaAccount.IdMaxLength);
        });
    }
}
