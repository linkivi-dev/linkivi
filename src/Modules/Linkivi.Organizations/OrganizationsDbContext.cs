using Linkivi.Modularity;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Organizations;

internal sealed class OrganizationsDbContext(
    DbContextOptions<OrganizationsDbContext> options, ICurrentOrganization currentOrganization)
    : ModuleDbContext<OrganizationsDbContext>(options, currentOrganization), IModuleSchema
{
    public static string Schema => "organizations";

    public DbSet<Organization> Organizations => Set<Organization>();

    public DbSet<Zone> Zones => Set<Zone>();

    public DbSet<Membership> Memberships => Set<Membership>();

    public DbSet<Invitation> Invitations => Set<Invitation>();

    protected override void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Organization>(organization =>
        {
            organization.Property(o => o.Name).HasMaxLength(IOrganizationDirectory.NameMaxLength);
            organization.Property(o => o.TimeZone).HasMaxLength(64);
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
            membership.HasIndex(m => m.AccountId);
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
    }
}
