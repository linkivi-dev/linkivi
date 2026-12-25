using Linkivi.Modularity;
using Linkivi.Playlists.Picked;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

internal sealed class PlaylistsDbContext(DbContextOptions<PlaylistsDbContext> options, ICurrentOrganization currentOrganization)
    : ModuleDbContext<PlaylistsDbContext>(options, currentOrganization), IModuleSchema
{
    public static string Schema => "playlists";

    public DbSet<Playlist> Playlists => Set<Playlist>();

    public DbSet<PlaylistItem> Items => Set<PlaylistItem>();

    public DbSet<PlaylistMediaLink> MediaLinks => Set<PlaylistMediaLink>();

    public DbSet<DisabledApplication> DisabledApplications => Set<DisabledApplication>();

    public DbSet<InstalledApplication> InstalledApplications => Set<InstalledApplication>();

    public DbSet<PickedFile> PickedFiles => Set<PickedFile>();

    public DbSet<Compositions.CompositionTemplate> Templates => Set<Compositions.CompositionTemplate>();

    public DbSet<Compositions.SavedComposition> Library => Set<Compositions.SavedComposition>();

    public DbSet<HtmlPages.HtmlPage> HtmlPages => Set<HtmlPages.HtmlPage>();

    public DbSet<HtmlPages.HtmlPageDocument> HtmlPageDocuments => Set<HtmlPages.HtmlPageDocument>();

    protected override void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Playlist>(playlist =>
        {
            playlist.ToTable("playlists");
            playlist.Property(p => p.Name).HasMaxLength(Playlist.NameMaxLength);
            playlist.Property(p => p.PublishedContent).HasColumnType("jsonb");
            playlist.Property(p => p.Version).IsRowVersion();
            playlist.HasIndex(p => new { p.OrganizationId, p.Name });
        });
        modelBuilder.Entity<PlaylistItem>(item =>
        {
            item.ToTable("items");
            item.Property(i => i.Application).HasMaxLength(32);
            item.Property(i => i.Settings).HasColumnType("jsonb");
            item.HasOne<Playlist>().WithMany().HasForeignKey(i => i.PlaylistId).OnDelete(DeleteBehavior.Cascade);
            item.HasIndex(i => new { i.PlaylistId, i.Position });
        });
        modelBuilder.Entity<PlaylistMediaLink>(link =>
        {
            link.ToTable("media_links");
            link.HasKey(l => new { l.PlaylistId, l.MediaId });
            link.HasOne<Playlist>().WithMany().HasForeignKey(l => l.PlaylistId).OnDelete(DeleteBehavior.Cascade);
            link.HasIndex(l => new { l.OrganizationId, l.MediaId });
        });
        modelBuilder.Entity<DisabledApplication>(disabled =>
        {
            disabled.ToTable("disabled_applications");
            disabled.HasKey(d => new { d.OrganizationId, d.Application });
            disabled.Property(d => d.Application).HasMaxLength(32);
        });
        modelBuilder.Entity<InstalledApplication>(installed =>
        {
            installed.ToTable("installed_applications");
            installed.HasKey(i => new { i.OrganizationId, i.Application });
            installed.Property(i => i.Application).HasMaxLength(32);
        });
        modelBuilder.Entity<PickedFile>(file =>
        {
            file.ToTable("picked_files");
            file.Property(f => f.Id).ValueGeneratedNever();
            file.Property(f => f.Source).HasMaxLength(32);
            file.Property(f => f.FileId).HasMaxLength(200);
            file.Property(f => f.Name).HasMaxLength(PickedFile.NameMaxLength);
            file.Property(f => f.Problem).HasConversion<string>().HasMaxLength(16);

            // One copy per file and per company, whatever the number of contents (applications.md, rule 134).
            file.HasIndex(f => new { f.OrganizationId, f.Source, f.FileId, f.Video, f.Page }).IsUnique();
        });
        modelBuilder.Entity<Compositions.CompositionTemplate>(template =>
        {
            template.ToTable("composition_templates");
            template.Property(t => t.Name).HasMaxLength(Compositions.CompositionTypes.NameMaxLength);
            template.Property(t => t.Document).HasColumnType("jsonb");
            template.HasIndex(t => new { t.OrganizationId, t.Name });
        });
        modelBuilder.Entity<Compositions.SavedComposition>(composition =>
        {
            composition.ToTable("compositions");
            composition.Property(c => c.Name).HasMaxLength(Compositions.CompositionTypes.NameMaxLength);
            composition.Property(c => c.Document).HasColumnType("jsonb");
            composition.Property(c => c.Version).IsRowVersion();
            composition.HasIndex(c => new { c.OrganizationId, c.UpdatedAt });
        });
        modelBuilder.Entity<HtmlPages.HtmlPage>(page =>
        {
            page.ToTable("html_pages");
            page.Property(p => p.Name).HasMaxLength(global::Linkivi.Playlists.HtmlPages.HtmlPage.NameMaxLength);
            page.Property(p => p.Version).IsRowVersion();
            page.HasIndex(p => new { p.OrganizationId, p.UpdatedAt });
        });
        modelBuilder.Entity<HtmlPages.HtmlPageDocument>(document =>
        {
            document.ToTable("html_page_documents");
            document.Property(d => d.Id).ValueGeneratedNever();
            document.HasIndex(d => new { d.OrganizationId, d.CreatedAt });
        });
    }
}
