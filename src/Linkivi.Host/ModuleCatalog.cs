using Linkivi.Modularity;

namespace Linkivi.Host;

/// <summary>
/// The business modules loaded by the host. A new module is added here, and nowhere else.
/// </summary>
internal static class ModuleCatalog
{
    public static IReadOnlyList<IModule> All { get; } = [];
}
