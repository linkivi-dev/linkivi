using Linkivi.Accounts.Contracts;
using Linkivi.Media.Contracts;
using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Linkivi.Playlists.Picked;

/// <summary>
/// Follows the copies the contents wait for (applications.md, rule 135; ADR 0048), every 3 seconds and only while there are some, company by
/// company, as the member who asked with the rights they have now (ADR 0017). Nothing is kept in memory: a restart changes nothing.
/// </summary>
internal sealed partial class PickedFilesWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<PickedFilesWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(3), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                await RunAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                LogFailed(logger, error);
            }
        }
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        List<(Guid Organization, Guid Member)> waiting;
        await using (var scope = scopes.CreateAsyncScope())
        {
            waiting = (await scope.ServiceProvider.GetRequiredService<PlaylistsDbContext>().PickedFiles.IgnoreQueryFilters()
                .Where(f => f.CopyId != null || f.NextMediaId != null).OrderBy(f => f.RequestedAt)
                .Select(f => new { f.OrganizationId, f.RequestedBy }).ToListAsync(cancellationToken).ConfigureAwait(false))
                .Select(f => (f.OrganizationId, f.RequestedBy)).Distinct().ToList();
        }

        foreach (var company in waiting.GroupBy(w => w.Organization))
        {
            try
            {
                await SettleAsync(company.Key, company.Select(w => w.Member).ToList(), cancellationToken).ConfigureAwait(false);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                LogFailed(logger, error);
            }
        }
    }

    /// <summary>One member who is still there is enough for the whole company; when none is, the copies stop.</summary>
    private async Task SettleAsync(Guid organization, List<Guid> members, CancellationToken cancellationToken)
    {
        foreach (var member in members)
        {
            await using var scope = scopes.CreateAsyncScope();
            if (await scope.ServiceProvider.GetRequiredService<IActingPerson>().EnterAsync(member, organization, cancellationToken).ConfigureAwait(false))
            {
                await scope.ServiceProvider.GetRequiredService<PickedCopies>().SettleAsync(cancellationToken).ConfigureAwait(false);
                return;
            }
        }

        await using var last = scopes.CreateAsyncScope();
        last.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(organization);
        await last.ServiceProvider.GetRequiredService<PlaylistsDbContext>().PickedFiles.Where(f => f.CopyId != null || f.NextMediaId != null)
            .ExecuteUpdateAsync(s => s.SetProperty(f => f.CopyId, (Guid?)null).SetProperty(f => f.NextMediaId, (Guid?)null).SetProperty(f => f.Problem, LibraryCopyProblem.Refused), cancellationToken)
            .ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The copies the contents of the lists wait for could not be followed.")]
    private static partial void LogFailed(ILogger logger, Exception error);
}
