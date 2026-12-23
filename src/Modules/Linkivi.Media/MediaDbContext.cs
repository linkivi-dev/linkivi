using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Media;

internal sealed class MediaDbContext(DbContextOptions<MediaDbContext> options, ICurrentOrganization currentOrganization)
    : ModuleDbContext<MediaDbContext>(options, currentOrganization), IModuleSchema
{
    public static string Schema => "media";

    public DbSet<MediaItem> Items => Set<MediaItem>();

    protected override void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MediaItem>(item =>
        {
            item.ToTable("items");
            item.Property(i => i.Name).HasMaxLength(MediaItem.NameMaxLength);
            item.Property(i => i.Kind).HasConversion<string>().HasMaxLength(16);
            item.Property(i => i.State).HasConversion<string>().HasMaxLength(16);
            item.Property(i => i.Failure).HasConversion<string>().HasMaxLength(16);
            item.Property(i => i.SourceFormat).HasMaxLength(8);
            item.Property(i => i.ContentType).HasMaxLength(64);
            item.Property(i => i.Extension).HasMaxLength(8);
            item.Property(i => i.Version).IsRowVersion();
            item.HasIndex(i => new { i.OrganizationId, i.CreatedAt });
        });
    }
}
