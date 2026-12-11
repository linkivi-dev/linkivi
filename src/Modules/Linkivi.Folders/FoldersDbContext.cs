using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Folders;

internal sealed class FoldersDbContext(DbContextOptions<FoldersDbContext> options, ICurrentOrganization currentOrganization)
    : ModuleDbContext<FoldersDbContext>(options, currentOrganization), IModuleSchema
{
    public static string Schema => "folders";

    public DbSet<Folder> Folders => Set<Folder>();

    public DbSet<FolderItem> Items => Set<FolderItem>();

    protected override void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Folder>(folder =>
        {
            folder.ToTable("folders");
            folder.Property(f => f.Kind).HasConversion<string>().HasMaxLength(16);
            folder.Property(f => f.Name).HasMaxLength(Contracts.IFolders.NameMaxLength);
            folder.HasIndex(f => new { f.OrganizationId, f.Kind });
        });
        modelBuilder.Entity<FolderItem>(item =>
        {
            item.ToTable("items");
            item.HasKey(i => new { i.OrganizationId, i.Kind, i.ItemId });
            item.Property(i => i.Kind).HasConversion<string>().HasMaxLength(16);
            item.HasOne<Folder>().WithMany().HasForeignKey(i => i.FolderId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
