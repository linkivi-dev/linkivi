using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>Counts the companies that installed an application, across organizations: for the console only (administration.md, rule 14).</summary>
internal sealed class ApplicationCensus(PlaylistsDbContext db) : IApplicationCensus
{
    public Task<int> CompaniesWithAsync(IReadOnlyCollection<string> applications, CancellationToken cancellationToken = default) =>
        db.InstalledApplications.IgnoreQueryFilters().Where(i => applications.Contains(i.Application)).Select(i => i.OrganizationId).Distinct()
            .CountAsync(cancellationToken);
}
