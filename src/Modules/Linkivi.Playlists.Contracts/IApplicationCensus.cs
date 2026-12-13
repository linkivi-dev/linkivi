namespace Linkivi.Playlists.Contracts;

/// <summary>
/// How many companies installed an application, across the whole platform: the console says how many a provider unplugged would
/// lock (administration.md, rule 14). Read by the server and the Linkivi team only.
/// </summary>
public interface IApplicationCensus
{
    /// <summary>The companies that installed at least one of these applications.</summary>
    Task<int> CompaniesWithAsync(IReadOnlyCollection<string> applications, CancellationToken cancellationToken = default);
}
