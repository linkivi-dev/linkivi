using Linkivi.Integrations.Added;
using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Integrations;

/// <summary>The platform's integrations (ADR 0035): no row belongs to an organization, so no organization filter applies.</summary>
internal sealed class IntegrationsDbContext(DbContextOptions<IntegrationsDbContext> options, ICurrentOrganization currentOrganization)
    : ModuleDbContext<IntegrationsDbContext>(options, currentOrganization), IModuleSchema
{
    public static string Schema => "integrations";

    private static readonly string[] Addresses = ["Discovery", "AuthorizeAddress", "TokenAddress", "ProfileAddress", "Issuer"];

    private static readonly string[] Fields = ["Scopes", "IdField", "EmailField", "VerifiedField", "NameField", "TestedSubject", "TestedName"];

    public DbSet<PluggedProvider> Providers => Set<PluggedProvider>();

    public DbSet<ProviderEvent> Events => Set<ProviderEvent>();

    public DbSet<AddedProvider> AddedProviders => Set<AddedProvider>();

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
            provider.Property(p => p.AccountName).HasMaxLength(PluggedProvider.IdMaxLength);
            provider.Property(p => p.WebhookId).HasMaxLength(PluggedProvider.ShortIdMaxLength * 2);
            provider.Property(p => p.PortalId).HasMaxLength(PluggedProvider.ShortIdMaxLength * 2);
            provider.Property(p => p.Address).HasMaxLength(PluggedProvider.IdMaxLength);
            provider.Property(p => p.Region).HasMaxLength(PluggedProvider.ShortIdMaxLength);
            provider.Property(p => p.Bucket).HasMaxLength(PluggedProvider.ShortIdMaxLength * 2);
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
        modelBuilder.Entity<AddedProvider>(added =>
        {
            added.ToTable("added_providers");
            added.HasKey(a => a.Key);
            added.Property(a => a.Key).HasMaxLength(PluggedProvider.KeyMaxLength);
            added.Property(a => a.Name).HasMaxLength(AddedProvider.NameMaxLength);
            added.Property(a => a.Protocol).HasConversion<string>().HasMaxLength(20);
            foreach (var address in Addresses)
            {
                added.Property<string>(address).HasMaxLength(AddedProvider.AddressMaxLength);
            }

            foreach (var field in Fields)
            {
                added.Property<string>(field).HasMaxLength(AddedProvider.FieldMaxLength);
            }

            added.Property(a => a.LogoType).HasMaxLength(20);
            added.Property(a => a.TestedEmail).HasMaxLength(ProviderEvent.ByMaxLength);
            added.Property(a => a.Trial).HasColumnType("jsonb");
            added.Ignore(a => a.TestPassed);
        });
    }
}
