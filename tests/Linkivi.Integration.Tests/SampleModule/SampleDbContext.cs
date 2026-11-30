using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Integration.Tests.SampleModule;

/// <summary>A test-only module database, used to prove the module database conventions.</summary>
public sealed class SampleDbContext(DbContextOptions<SampleDbContext> options, ICurrentOrganization currentOrganization)
    : ModuleDbContext<SampleDbContext>(options, currentOrganization), IModuleSchema
{
    public static string Schema => "sample";

    public DbSet<SampleNote> SampleNotes => Set<SampleNote>();
}

public sealed class SampleNote
{
    public Guid Id { get; set; }

    public required string BodyText { get; set; }
}
