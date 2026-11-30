namespace Linkivi.Modularity;

/// <summary>
/// The PostgreSQL schema that holds every table of a module.
/// </summary>
public interface IModuleSchema
{
    static abstract string Schema { get; }
}
