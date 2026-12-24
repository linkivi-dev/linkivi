using Linkivi.Modularity;
using Linkivi.Screens.Remote;
using Linkivi.Screens.Scenes;
using Linkivi.Screens.Updates;
using Linkivi.Screens.Widgets;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens;

internal sealed class ScreensDbContext(DbContextOptions<ScreensDbContext> options, ICurrentOrganization currentOrganization)
    : ModuleDbContext<ScreensDbContext>(options, currentOrganization), IModuleSchema
{
    public static string Schema => "screens";

    public DbSet<Screen> Screens => Set<Screen>();

    public DbSet<ScreenContact> Contacts => Set<ScreenContact>();

    public DbSet<ScreenCommand> Commands => Set<ScreenCommand>();

    public DbSet<PlayerUpdate> Updates => Set<PlayerUpdate>();

    public DbSet<PairingRequest> PairingRequests => Set<PairingRequest>();

    public DbSet<ScheduledPublication> Publications => Set<ScheduledPublication>();

    public DbSet<Schedules.PlaylistSchedule> Schedules => Set<Schedules.PlaylistSchedule>();

    public DbSet<EnabledWidget> EnabledWidgets => Set<EnabledWidget>();

    public DbSet<PlacedWidget> PlacedWidgets => Set<PlacedWidget>();

    public DbSet<Scene> Scenes => Set<Scene>();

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
            screen.Property(s => s.PublishedScenes).HasDefaultValue("");
            screen.HasIndex(s => new { s.OrganizationId, s.SceneId });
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
        modelBuilder.Entity<EnabledWidget>(enabled =>
        {
            enabled.ToTable("enabled_widgets");
            enabled.HasKey(e => new { e.OrganizationId, e.Kind });
            enabled.Property(e => e.Kind).HasConversion<string>().HasMaxLength(16);
        });
        modelBuilder.Entity<PlacedWidget>(widget =>
        {
            widget.ToTable("screen_widgets");
            widget.Property(w => w.Kind).HasConversion<string>().HasMaxLength(16);
            widget.Property(w => w.Place).HasConversion<string>().HasMaxLength(16);
            widget.Property(w => w.Size).HasConversion<string>().HasMaxLength(16);
            widget.Property(w => w.Look).HasConversion<string>().HasMaxLength(16);
            widget.Property(w => w.Settings).HasConversion(
                settings => System.Text.Json.JsonSerializer.Serialize(settings, (System.Text.Json.JsonSerializerOptions?)null),
                text => System.Text.Json.JsonSerializer.Deserialize<WidgetSettings>(text, (System.Text.Json.JsonSerializerOptions?)null) ?? new WidgetSettings());
            widget.HasIndex(w => new { w.ScreenId, w.Kind }).IsUnique();
            widget.HasIndex(w => new { w.SceneId, w.Kind }).IsUnique();
            widget.HasOne<Screen>().WithMany().HasForeignKey(w => w.ScreenId).OnDelete(DeleteBehavior.Cascade);
            widget.HasOne<Scene>().WithMany().HasForeignKey(w => w.SceneId).OnDelete(DeleteBehavior.Cascade);
            widget.ToTable(t => t.HasCheckConstraint("ck_screen_widgets_holder", "(screen_id IS NULL) <> (scene_id IS NULL)"));
        });
        modelBuilder.Entity<Scene>(scene =>
        {
            scene.ToTable("scenes");
            scene.Property(s => s.Name).HasMaxLength(Scene.NameMaxLength);
            scene.Property(s => s.Orientation).HasConversion<string>().HasMaxLength(16);
            scene.Property(s => s.Layout).HasConversion<string>().HasMaxLength(16);
            scene.Ignore(s => s.Parts);
            scene.Ignore(s => s.Fixed);
            scene.Ignore(s => s.FixedMedia);
            scene.Property(s => s.Version).IsRowVersion();
            scene.HasIndex(s => new { s.OrganizationId, s.Name });
        });
        modelBuilder.Entity<ScreenContact>(contact =>
        {
            contact.ToTable("contacts");
            contact.HasKey(c => c.ScreenId);
            contact.Property(c => c.PlayerType).HasMaxLength(ScreenContact.TextMaxLength);
            contact.Property(c => c.PlayerVersion).HasMaxLength(ScreenContact.TextMaxLength);
            contact.Property(c => c.System).HasMaxLength(ScreenContact.TextMaxLength);
            contact.Property(c => c.UpdateMode).HasMaxLength(16);
            contact.Property(c => c.ConfirmedRevision).HasMaxLength(ScreenContact.TextMaxLength);
            contact.HasOne<Screen>().WithOne().HasForeignKey<ScreenContact>(c => c.ScreenId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<ScreenCommand>(command =>
        {
            command.ToTable("screen_commands");
            command.Property(c => c.Action).HasConversion<string>().HasMaxLength(16);
            command.Property(c => c.State).HasConversion<string>().HasMaxLength(16);
            command.Property(c => c.Version).HasMaxLength(ScreenContact.TextMaxLength);
            command.Ignore(c => c.IsOrder);
            command.HasIndex(c => new { c.ScreenId, c.AskedAt });
            command.HasIndex(c => c.OrganizationId).HasFilter("state = 'Sent'");
            command.HasOne<Screen>().WithMany().HasForeignKey(c => c.ScreenId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<PlayerUpdate>(update =>
        {
            update.ToTable("player_updates");
            update.HasKey(u => u.ScreenId);
            update.Property(u => u.State).HasConversion<string>().HasMaxLength(16);
            update.Property(u => u.Failure).HasConversion<string>().HasMaxLength(16);
            update.Property(u => u.Version).HasMaxLength(ScreenContact.TextMaxLength);
            update.Property(u => u.RowVersion).IsRowVersion();
            update.HasIndex(u => u.OrganizationId).HasFilter("state not in ('Done', 'Failed', 'Stopped')");
            update.HasOne<Screen>().WithOne().HasForeignKey<PlayerUpdate>(u => u.ScreenId).OnDelete(DeleteBehavior.Cascade);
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
