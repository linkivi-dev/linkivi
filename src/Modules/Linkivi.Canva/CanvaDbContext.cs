using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Canva;

internal sealed class CanvaDbContext(DbContextOptions<CanvaDbContext> options, ICurrentOrganization currentOrganization)
    : ModuleDbContext<CanvaDbContext>(options, currentOrganization), IModuleSchema
{
    public static string Schema => "canva";

    public DbSet<CanvaAccount> Accounts => Set<CanvaAccount>();

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<CanvaAccount>(account =>
        {
            account.ToTable("accounts");
            account.HasKey(a => a.OrganizationId);
            account.Property(a => a.OrganizationId).ValueGeneratedNever();
            account.Property(a => a.UserId).HasMaxLength(CanvaAccount.IdMaxLength);
            account.Property(a => a.TeamId).HasMaxLength(CanvaAccount.IdMaxLength);
            account.Property(a => a.DisplayName).HasMaxLength(CanvaAccount.NameMaxLength);
        });
}
