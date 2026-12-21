using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Immich;

internal sealed class ImmichDbContext(DbContextOptions<ImmichDbContext> options, ICurrentOrganization currentOrganization)
    : ModuleDbContext<ImmichDbContext>(options, currentOrganization), IModuleSchema
{
    public static string Schema => "immich";

    public DbSet<ImmichAccount> Accounts => Set<ImmichAccount>();

    public DbSet<ImmichPreference> Preferences => Set<ImmichPreference>();

    protected override void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ImmichAccount>(account =>
        {
            account.ToTable("accounts");
            account.HasKey(a => a.OrganizationId);
            account.Property(a => a.OrganizationId).ValueGeneratedNever();
            account.Property(a => a.Address).HasMaxLength(ImmichAccount.AddressMaxLength);
            account.Property(a => a.KeyEnd).HasMaxLength(4);
            account.Property(a => a.UserName).HasMaxLength(ImmichAccount.NameMaxLength);
            account.Property(a => a.Version).HasMaxLength(32);
        });
        modelBuilder.Entity<ImmichPreference>(preference =>
        {
            preference.ToTable("preferences");
            preference.HasKey(p => p.OrganizationId);
            preference.Property(p => p.OrganizationId).ValueGeneratedNever();
        });
    }
}
