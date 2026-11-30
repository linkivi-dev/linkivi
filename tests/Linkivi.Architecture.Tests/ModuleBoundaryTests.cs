using System.Reflection;

namespace Linkivi.Architecture.Tests;

public class ModuleBoundaryTests
{
    [Fact]
    public void The_solution_respects_module_boundaries()
    {
        var references = LinkiviAssemblies();

        Assert.Contains(ModuleBoundaryRules.Host, references.Keys);
        Assert.Contains(ModuleBoundaryRules.Kernel, references.Keys);
        Assert.Empty(ModuleBoundaryRules.Violations(references));
    }

    [Fact]
    public void A_module_may_use_the_kernel_and_contracts() =>
        Assert.Empty(ModuleBoundaryRules.Violations(Map(
            ("Linkivi.Screens", ["Linkivi.Modularity", "Linkivi.Ui", "Linkivi.Screens.Contracts", "Linkivi.Media.Contracts"]))));

    [Fact]
    public void A_module_must_not_use_another_module() =>
        Assert.Equal(
            ["Linkivi.Screens must not reference Linkivi.Media"],
            ModuleBoundaryRules.Violations(Map(("Linkivi.Screens", ["Linkivi.Media"]))));

    [Fact]
    public void A_module_must_not_use_the_host() =>
        Assert.Single(ModuleBoundaryRules.Violations(Map(("Linkivi.Screens", ["Linkivi.Host"]))));

    [Fact]
    public void Contracts_only_see_other_contracts()
    {
        Assert.Empty(ModuleBoundaryRules.Violations(Map(("Linkivi.Screens.Contracts", ["Linkivi.Media.Contracts"]))));
        Assert.Single(ModuleBoundaryRules.Violations(Map(("Linkivi.Screens.Contracts", ["Linkivi.Screens"]))));
    }

    [Fact]
    public void The_kernel_sees_no_linkivi_assembly() =>
        Assert.Single(ModuleBoundaryRules.Violations(Map(("Linkivi.Modularity", ["Linkivi.Screens.Contracts"]))));

    [Fact]
    public void The_interface_components_see_no_linkivi_assembly() =>
        Assert.Single(ModuleBoundaryRules.Violations(Map(("Linkivi.Ui", ["Linkivi.Accounts.Contracts"]))));

    [Fact]
    public void Framework_references_are_ignored() =>
        Assert.Empty(ModuleBoundaryRules.Violations(Map(("Linkivi.Screens", ["System.Runtime", "Npgsql"]))));

    private static Dictionary<string, IReadOnlyCollection<string>> Map(params (string Assembly, string[] References)[] entries) =>
        entries.ToDictionary(e => e.Assembly, e => (IReadOnlyCollection<string>)e.References);

    /// <summary>Every Linkivi assembly reachable from the host, with the Linkivi assemblies it references.</summary>
    private static Dictionary<string, IReadOnlyCollection<string>> LinkiviAssemblies()
    {
        var result = new Dictionary<string, IReadOnlyCollection<string>>();
        var pending = new Queue<AssemblyName>([typeof(Program).Assembly.GetName()]);
        while (pending.TryDequeue(out var name))
        {
            if (name.Name is null || !name.Name.StartsWith("Linkivi", StringComparison.Ordinal) || result.ContainsKey(name.Name))
            {
                continue;
            }

            var referenced = Assembly.Load(name).GetReferencedAssemblies();
            result[name.Name] = referenced.Select(r => r.Name ?? string.Empty).ToList();
            foreach (var reference in referenced)
            {
                pending.Enqueue(reference);
            }
        }

        return result;
    }
}
