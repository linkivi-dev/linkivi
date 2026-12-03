using Linkivi.Modularity;
using Linkivi.Screens.Widgets;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens;

internal sealed class ScreensDbContext(DbContextOptions<ScreensDbContext> options, ICurrentOrganization currentOrganization)
    : ModuleDbContext<ScreensDbContext>(options, currentOrganization), IModuleSchema
{
    public static string Schema => "screens";

    public DbSet<Screen> Screens => Set<Screen>();

    public DbSet<ScreenContact> Contacts => Set<ScreenContact>();

    public DbSet<PairingRequest> PairingRequests => Set<PairingRequest>();

    public DbSet<ScheduledPublication> Publications => Set<ScheduledPublication>();

    public DbSet<Schedules.PlaylistSchedule> Schedules => Set<Schedules.PlaylistSchedule>();

    public DbSet<Widget> Widgets => Set<Widget>();

    public DbSet<WidgetCut> WidgetCuts => Set<WidgetCut>();

    protected override void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Screen>(screen =>
        {
            screen.ToTable("screens");
            screen.Property(s => s.Name).HasMaxLength(Screen.NameMaxLength);
            screen.Property(s => s.TokenHash).HasMaxLength(64);
            screen.Property(s => s.Orientation).HasConversion<string>().HasMaxLength(16);
            screen.Property(s => s.Rotation).HasConversion<string>().HasMaxLength(16);
            screen.Ignore(s => s.Shape);
            screen.Property(s => s.PublishedName).HasMaxLength(Screen.NameMaxLength);
            screen.Property(s => s.PublishedOrientation).HasConversion<string>().HasMaxLength(16);
            screen.Property(s => s.PublishedRotation).HasConversion<string>().HasMaxLength(16);
            screen.Ignore(s => s.PublishedShape);
            screen.Property(s => s.PublishedAgenda).HasDefaultValue("");
            screen.Property(s => s.PublishedWidgets).HasDefaultValue("");
            screen.Property(s => s.Version).IsRowVersion();
            screen.HasIndex(s => s.TokenHash).IsUnique();
            screen.HasIndex(s => new { s.OrganizationId, s.PlaylistId });
            screen.HasOne<ScheduledPublication>().WithMany().HasForeignKey(s => s.ScheduledPublicationId).OnDelete(DeleteBehavior.SetNull);
        });
        modelBuilder.Entity<ScheduledPublication>(publication =>
        {
            publication.ToTable("scheduled_publications");
            publication.Property(p => p.State).HasConversion<string>().HasMaxLength(16);
            publication.Property(p => p.Failure).HasConversion<string>().HasMaxLength(16);
            publication.Property(p => p.Outside).HasMaxLength(Screen.NameMaxLength);
            publication.Property(p => p.Version).IsRowVersion();
            publication.HasIndex(p => new { p.State, p.At });
        });
        modelBuilder.Entity<Schedules.PlaylistSchedule>(schedule =>
        {
            schedule.ToTable("schedules");
            schedule.Property(s => s.Target).HasConversion<string>().HasMaxLength(16);
            schedule.Property(s => s.Kind).HasConversion<string>().HasMaxLength(16).HasDefaultValue(Linkivi.Screens.Schedules.ScheduleKind.List);
            schedule.Ignore(s => s.Slot);
            schedule.HasIndex(s => new { s.OrganizationId, s.Rank });
        });
        modelBuilder.Entity<Widget>(widget =>
        {
            widget.ToTable("widgets");
            widget.Property(w => w.Kind).HasConversion<string>().HasMaxLength(16);
            widget.Property(w => w.Name).HasMaxLength(Widget.NameMaxLength);
            widget.Property(w => w.Place).HasConversion<string>().HasMaxLength(16);
            widget.Property(w => w.Size).HasConversion<string>().HasMaxLength(16);
            widget.Property(w => w.Look).HasConversion<string>().HasMaxLength(16);
            widget.Property(w => w.Settings).HasConversion(
                settings => System.Text.Json.JsonSerializer.Serialize(settings, (System.Text.Json.JsonSerializerOptions?)null),
                text => System.Text.Json.JsonSerializer.Deserialize<WidgetSettings>(text, (System.Text.Json.JsonSerializerOptions?)null) ?? new WidgetSettings());
            widget.Property(w => w.Version).IsRowVersion();
            widget.HasIndex(w => new { w.OrganizationId, w.CreatedAt });
        });
        modelBuilder.Entity<WidgetCut>(cut =>
        {
            cut.ToTable("widget_cuts");
            cut.HasKey(c => new { c.WidgetId, c.ScreenId });
            cut.HasOne<Widget>().WithMany().HasForeignKey(c => c.WidgetId).OnDelete(DeleteBehavior.Cascade);
            cut.HasOne<Screen>().WithMany().HasForeignKey(c => c.ScreenId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<ScreenContact>(contact =>
        {
            contact.ToTable("contacts");
            contact.HasKey(c => c.ScreenId);
            contact.Property(c => c.PlayerType).HasMaxLength(ScreenContact.TextMaxLength);
            contact.Property(c => c.PlayerVersion).HasMaxLength(ScreenContact.TextMaxLength);
            contact.Property(c => c.ConfirmedRevision).HasMaxLength(ScreenContact.TextMaxLength);
            contact.HasOne<Screen>().WithOne().HasForeignKey<ScreenContact>(c => c.ScreenId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<PairingRequest>(request =>
        {
            request.ToTable("pairing_requests");
            request.Property(r => r.Code).HasMaxLength(6);
            request.Property(r => r.SecretHash).HasMaxLength(64);
            request.Property(r => r.Device).HasMaxLength(Player.PairingDevice.DeviceMaxLength);
            request.HasIndex(r => r.Code).IsUnique();
            request.HasIndex(r => r.SecretHash).IsUnique();
        });
    }
}
