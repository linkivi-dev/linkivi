using System.Text.Json;
using System.Text.Json.Serialization;
using Linkivi.Modularity;
using Linkivi.Organizations.Billing;
using Linkivi.Organizations.Contracts;
using Linkivi.Organizations.Journal;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Organizations;

internal sealed class OrganizationsDbContext(
    DbContextOptions<OrganizationsDbContext> options, ICurrentOrganization currentOrganization)
    : ModuleDbContext<OrganizationsDbContext>(options, currentOrganization), IModuleSchema
{
    public static string Schema => "organizations";

    /// <summary>Journal details as JSON, roles by name so that the stored lines survive a reordering.</summary>
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public DbSet<Organization> Organizations => Set<Organization>();

    public DbSet<Zone> Zones => Set<Zone>();

    public DbSet<Membership> Memberships => Set<Membership>();

    public DbSet<Invitation> Invitations => Set<Invitation>();

    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();

    /// <summary>The prices of the platform: one line, outside any organization (ADR 0038).</summary>
    public DbSet<BillingSettings> BillingSettings => Set<BillingSettings>();

    public DbSet<Subscription> Subscriptions => Set<Subscription>();

    protected override void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Organization>(organization =>
        {
            organization.Property(o => o.Name).HasMaxLength(IOrganizationDirectory.NameMaxLength);
            organization.Property(o => o.TimeZone).HasMaxLength(64);
            organization.Property(o => o.Language).HasMaxLength(8);
            organization.Property(o => o.ScreenSettingsCode).HasMaxLength(ScreenSettingsCodes.Length);
            organization.Property(o => o.Plan).HasConversion<string>().HasMaxLength(16);
            organization.Property(o => o.Suspension).HasConversion<string>().HasMaxLength(16);
            organization.Property(o => o.SuspensionReason).HasMaxLength(Organization.SuspensionReasonMaxLength);
            organization.Ignore(o => o.Offer);
            organization.HasQueryFilter(o => (Guid?)o.Id == CurrentOrganizationId);
        });

        modelBuilder.Entity<Zone>(zone =>
        {
            zone.Property(z => z.Name).HasMaxLength(Zone.NameMaxLength);
            zone.Property(z => z.NormalizedName).HasMaxLength(Zone.NameMaxLength);
            zone.HasOne<Organization>().WithMany().HasForeignKey(z => z.OrganizationId);
            zone.HasIndex(z => new { z.OrganizationId, z.NormalizedName }).IsUnique();
            zone.HasIndex(z => z.OrganizationId).IsUnique().HasFilter("is_default").HasDatabaseName("ix_zones_one_default");
        });

        modelBuilder.Entity<Membership>(membership =>
        {
            membership.Property(m => m.Role).HasConversion<string>().HasMaxLength(16);
            membership.HasOne<Organization>().WithMany().HasForeignKey(m => m.OrganizationId);
            membership.HasIndex(m => new { m.OrganizationId, m.AccountId }).IsUnique();
            membership.HasIndex(m => m.AccountId).IsUnique();
            membership.HasIndex(m => m.OrganizationId).IsUnique().HasFilter("role = 'Owner'").HasDatabaseName("ix_memberships_one_owner");
            membership.Property(m => m.IsActive).HasDefaultValue(true);
            membership.Property(m => m.AllZones).HasDefaultValue(true);
            membership.Property(m => m.Version).IsRowVersion();
        });

        modelBuilder.Entity<Invitation>(invitation =>
        {
            invitation.Property(i => i.Email).HasMaxLength(256);
            invitation.Property(i => i.Version).IsRowVersion();
            invitation.Property(i => i.Role).HasConversion<string>().HasMaxLength(16);
            invitation.Property(i => i.Status).HasConversion<string>().HasMaxLength(16);
            invitation.Property(i => i.CodeHash).HasMaxLength(64);
            invitation.HasOne<Organization>().WithMany().HasForeignKey(i => i.OrganizationId);
            invitation.HasIndex(i => new { i.OrganizationId, i.Email }).IsUnique()
                .HasFilter("status = 'Pending'").HasDatabaseName("ix_invitations_one_pending");
        });

        modelBuilder.Entity<BillingSettings>(settings =>
        {
            settings.Property(b => b.Id).ValueGeneratedNever();
            settings.Property(b => b.EssentialPrice).HasPrecision(10, 2);
            settings.Property(b => b.ProPrice).HasPrecision(10, 2);
            settings.Property(b => b.EssentialProductId).HasMaxLength(Subscription.IdMaxLength);
            settings.Property(b => b.ProProductId).HasMaxLength(Subscription.IdMaxLength);
            settings.Property(b => b.ProviderAccount).HasMaxLength(Subscription.IdMaxLength);
            settings.Property(b => b.StorageProductId).HasMaxLength(Subscription.IdMaxLength);
            settings.Property(b => b.StorageStepPrice).HasPrecision(10, 2);
            settings.Ignore(b => b.Terms);
            settings.ComplexProperty(b => b.Trial);
            settings.ComplexProperty(b => b.Essential);
            settings.ComplexProperty(b => b.Pro);
            settings.Property(b => b.TaxRateId).HasMaxLength(Subscription.IdMaxLength);
        });

        modelBuilder.Entity<Subscription>(subscription =>
        {
            subscription.Property(s => s.CustomerId).HasMaxLength(Subscription.IdMaxLength);
            subscription.Property(s => s.ProviderId).HasMaxLength(Subscription.IdMaxLength);
            subscription.Property(s => s.Card).HasMaxLength(64);
            subscription.Property(s => s.Plan).HasConversion<string>().HasMaxLength(16);
            subscription.Property(s => s.NextPlan).HasConversion<string>().HasMaxLength(16);
            subscription.Property(s => s.Period).HasConversion<string>().HasMaxLength(16);
            subscription.Property(s => s.State).HasConversion<string>().HasMaxLength(16);
            subscription.Property(s => s.MonthlyPrice).HasPrecision(10, 2);
            subscription.Property(s => s.NextPrice).HasPrecision(10, 2);
            subscription.Property(s => s.StoragePrice).HasPrecision(10, 2);
            subscription.Property(s => s.NextStoragePrice).HasPrecision(10, 2);
            subscription.Ignore(s => s.Paid);
            subscription.Ignore(s => s.Billed);
            subscription.HasOne<Organization>().WithMany().HasForeignKey(s => s.OrganizationId);
            subscription.HasIndex(s => s.OrganizationId).IsUnique();
            subscription.HasIndex(s => s.ProviderId).IsUnique();
        });

        modelBuilder.Entity<JournalEntry>(entry =>
        {
            entry.Property(e => e.Action).HasConversion<string>().HasMaxLength(32);
            entry.Property(e => e.Details).HasColumnType("jsonb").HasConversion(
                details => JsonSerializer.Serialize(details, JsonOptions),
                json => JsonSerializer.Deserialize<JournalDetails>(json, JsonOptions) ?? new JournalDetails());
            entry.HasOne<Organization>().WithMany().HasForeignKey(e => e.OrganizationId);
            entry.HasIndex(e => new { e.OrganizationId, e.At });
            entry.HasIndex(e => e.At);
        });
    }
}
