using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Linkivi.Modularity.Tests;

public class ModuleDatabasesTests
{
    [Fact]
    public void Registers_the_context_with_its_schema()
    {
        var services = new ServiceCollection();

        services.AddModuleDbContext<AlphaContext>();

        var database = Assert.Single(services.Select(d => d.ImplementationInstance).OfType<ModuleDatabase>());
        Assert.Equal(new ModuleDatabase(typeof(AlphaContext), "alpha"), database);
    }

    [Fact]
    public void Refuses_two_modules_on_the_same_schema()
    {
        var services = new ServiceCollection();
        services.AddModuleDbContext<AlphaContext>();

        var error = Assert.Throws<InvalidOperationException>(() => services.AddModuleDbContext<AlphaTwinContext>());
        Assert.Contains("alpha", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Refuses_an_invalid_schema() =>
        Assert.Throws<ArgumentException>(() => new ServiceCollection().AddModuleDbContext<PublicContext>());

    [Fact]
    public void Refuses_a_table_outside_the_module_schema()
    {
        var options = new DbContextOptionsBuilder<StrayContext>().UseNpgsql("Host=localhost").Options;
        using var context = new StrayContext(options);

        var error = Assert.Throws<InvalidOperationException>(() => context.Model);
        Assert.Contains("public.stray_notes", error.Message, StringComparison.Ordinal);
    }

    private sealed class AlphaContext(DbContextOptions<AlphaContext> options)
        : ModuleDbContext<AlphaContext>(options, new CurrentOrganization()), IModuleSchema
    {
        public static string Schema => "alpha";
    }

    private sealed class AlphaTwinContext(DbContextOptions<AlphaTwinContext> options)
        : ModuleDbContext<AlphaTwinContext>(options, new CurrentOrganization()), IModuleSchema
    {
        public static string Schema => "alpha";
    }

    private sealed class PublicContext(DbContextOptions<PublicContext> options)
        : ModuleDbContext<PublicContext>(options, new CurrentOrganization()), IModuleSchema
    {
        public static string Schema => "public";
    }

    private sealed class StrayContext(DbContextOptions<StrayContext> options)
        : ModuleDbContext<StrayContext>(options, new CurrentOrganization()), IModuleSchema
    {
        public static string Schema => "stray";

        protected override void ConfigureModel(ModelBuilder modelBuilder) =>
            modelBuilder.Entity<StrayNote>().ToTable("stray_notes", "public");
    }

    private sealed class StrayNote
    {
        public int Id { get; set; }
    }
}
