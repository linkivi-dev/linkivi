using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Integrations;

/// <summary>The platform's integrations (ADR 0035): no row belongs to an organization, so no organization filter applies.</summary>
internal sealed class IntegrationsDbContext(DbContextOptions<IntegrationsDbContext> options, ICurrentOrganization currentOrganization)
    : ModuleDbContext<IntegrationsDbContext>(options, currentOrganization), IModuleSchema
{
    public static string Schema => "integrations";

    public DbSet<PluggedProvider> Providers => Set<PluggedProvider>();

    public DbSet<ProviderEvent> Events => Set<ProviderEvent>();

    protected override void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PluggedProvider>(provider =>
        {
            provider.ToTable("providers");
            provider.HasKey(p => p.Key);
            provider.Property(p => p.Key).HasMaxLength(PluggedProvider.KeyMaxLength);
            provider.Property(p => p.ClientId).HasMaxLength(PluggedProvider.IdMaxLength);
            provider.Property(p => p.TeamId).HasMaxLength(PluggedProvider.ShortIdMaxLength);
            provider.Property(p => p.KeyId).HasMaxLength(PluggedProvider.ShortIdMaxLength);
            provider.Ignore(p => p.HasCredentials);
        });
        modelBuilder.Entity<ProviderEvent>(entry =>
        {
            entry.ToTable("events");
            entry.HasKey(e => e.Id);
            entry.Property(e => e.ProviderKey).HasMaxLength(PluggedProvider.KeyMaxLength);
            entry.Property(e => e.Action).HasConversion<string>().HasMaxLength(ProviderEvent.ActionMaxLength);
            entry.Property(e => e.By).HasMaxLength(ProviderEvent.ByMaxLength);
            entry.HasIndex(e => new { e.ProviderKey, e.At });
        });
    }
}
