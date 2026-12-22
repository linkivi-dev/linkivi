using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Google;

internal sealed class GoogleDbContext(DbContextOptions<GoogleDbContext> options, ICurrentOrganization currentOrganization)
    : ModuleDbContext<GoogleDbContext>(options, currentOrganization), IModuleSchema
{
    public static string Schema => "google";

    public DbSet<GoogleAccount> Accounts => Set<GoogleAccount>();

    public DbSet<GooglePreference> Preferences => Set<GooglePreference>();

    public DbSet<ChosenFile> Files => Set<ChosenFile>();

    public DbSet<GoogleCopy> Copies => Set<GoogleCopy>();

    protected override void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<GoogleAccount>(account =>
        {
            account.ToTable("accounts");
            account.HasKey(a => a.OrganizationId);
            account.Property(a => a.OrganizationId).ValueGeneratedNever();
            account.Property(a => a.Subject).HasMaxLength(GoogleAccount.IdMaxLength);
            account.Property(a => a.Email).HasMaxLength(GoogleAccount.EmailMaxLength);
        });
        modelBuilder.Entity<GooglePreference>(preference =>
        {
            preference.ToTable("preferences");
            preference.HasKey(p => p.OrganizationId);
            preference.Property(p => p.OrganizationId).ValueGeneratedNever();
        });
        modelBuilder.Entity<ChosenFile>(file =>
        {
            file.ToTable("files");
            file.HasKey(f => new { f.OrganizationId, f.FileId });
            file.Property(f => f.FileId).HasMaxLength(GoogleAccount.IdMaxLength);
            file.Property(f => f.Name).HasMaxLength(ChosenFile.NameMaxLength);
        });
        modelBuilder.Entity<GoogleCopy>(copy =>
        {
            copy.ToTable("copies");
            copy.Property(c => c.Id).ValueGeneratedNever();
            copy.Property(c => c.FileId).HasMaxLength(GoogleAccount.IdMaxLength);
            copy.Property(c => c.State).HasConversion<string>().HasMaxLength(16);
            copy.Property(c => c.Problem).HasConversion<string>().HasMaxLength(16);
            copy.HasIndex(c => c.State);
        });
    }
}
