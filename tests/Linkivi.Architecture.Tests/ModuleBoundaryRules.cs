namespace Linkivi.Architecture.Tests;

/// <summary>
/// Which Linkivi assembly may reference which. A business module (<c>Linkivi.X</c>) may use the
/// modularity kernel, the shared interface components, its own contracts and other modules'
/// contracts, never another module nor the host. Contracts only see other contracts. The kernel
/// and the interface components see no Linkivi assembly.
/// </summary>
public static class ModuleBoundaryRules
{
    public const string Host = "Linkivi.Host";
    public const string Kernel = "Linkivi.Modularity";
    public const string Ui = "Linkivi.Ui";
    private const string ContractsSuffix = ".Contracts";

    public static IReadOnlyList<string> Violations(IReadOnlyDictionary<string, IReadOnlyCollection<string>> references)
    {
        ArgumentNullException.ThrowIfNull(references);
        var violations = new List<string>();
        foreach (var (assembly, referenced) in references)
        {
            foreach (var target in referenced.Where(IsLinkivi))
            {
                if (!IsAllowed(assembly, target))
                {
                    violations.Add($"{assembly} must not reference {target}");
                }
            }
        }

        return violations;
    }

    private static bool IsAllowed(string assembly, string target) => assembly switch
    {
        Host => true,
        Kernel or Ui => false,
        _ when IsContracts(assembly) => IsContracts(target),
        _ => target is Kernel or Ui || IsContracts(target),
    };

    private static bool IsLinkivi(string name) =>
        name == "Linkivi" || name.StartsWith("Linkivi.", StringComparison.Ordinal);

    private static bool IsContracts(string name) => name.EndsWith(ContractsSuffix, StringComparison.Ordinal);
}
