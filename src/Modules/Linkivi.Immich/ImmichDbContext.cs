using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Immich;

internal sealed class ImmichDbContext(DbContextOptions<ImmichDbContext> options, ICurrentOrganization currentOrganization)
    : ModuleDbContext<ImmichDbContext>(options, currentOrganization), IModuleSchema
{
    public static string Schema => "immich";

    public DbSet<ImmichAccount> Accounts => Set<ImmichAccount>();

    public DbSet<ImmichPreference> Preferences => Set<ImmichPreference>();

    public DbSet<ImmichCopyJob> Copies => Set<ImmichCopyJob>();

    public DbSet<ImmichLibraryCopy> LibraryCopies => Set<ImmichLibraryCopy>();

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
        modelBuilder.Entity<ImmichCopyJob>(copy =>
        {
            copy.ToTable("copies");
            copy.HasKey(c => c.Id);
            copy.Property(c => c.AlbumId).HasMaxLength(64);
            copy.Property(c => c.AlbumName).HasMaxLength(ImmichCopyJob.NameMaxLength);
            copy.Property(c => c.State).HasConversion<string>().HasMaxLength(16);
            copy.Property(c => c.Problem).HasConversion<string>().HasMaxLength(16);
            copy.Property(c => c.Items).HasColumnType("jsonb");
            copy.Property(c => c.Kept).HasColumnType("jsonb");
            copy.Property(c => c.Refused).HasColumnType("jsonb");
            copy.HasIndex(c => new { c.OrganizationId, c.State });
        });
        modelBuilder.Entity<ImmichLibraryCopy>(copy =>
        {
            copy.ToTable("library_copies");
            copy.Property(c => c.Id).ValueGeneratedNever();
            copy.Property(c => c.ItemId).HasMaxLength(64);
            copy.Property(c => c.Name).HasMaxLength(ImmichLibraryCopy.NameMaxLength);
            copy.Property(c => c.State).HasConversion<string>().HasMaxLength(16);
            copy.Property(c => c.Problem).HasConversion<string>().HasMaxLength(16);
            copy.HasIndex(c => c.State);

            // Asked twice at the same moment, an item is copied once into the library, and once for the contents.
            copy.HasIndex(c => new { c.OrganizationId, c.ItemId, c.Attached }).IsUnique().HasFilter("state IN ('Waiting', 'Running')").HasDatabaseName("ix_library_copies_one_running");
        });
    }
}
