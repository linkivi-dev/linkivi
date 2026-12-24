using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Linkivi.Screens.Updates;

/// <summary>Makes the updates of the players go on in every organization, page open or not (ecrans.md, rule 66; ADR 0052).</summary>
internal sealed partial class PlayerUpdater(IServiceScopeFactory scopes, TimeProvider clock, ILogger<PlayerUpdater> logger) : BackgroundService
{
    public static readonly TimeSpan Every = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Every, clock);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                await RunAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                LogRunFailed(error);
            }
        }
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        List<Guid> organizations;
        await using (var scope = scopes.CreateAsyncScope())
        {
            organizations = await scope.ServiceProvider.GetRequiredService<ScreensDbContext>().Updates.IgnoreQueryFilters().AsNoTracking()
                .Where(u => PlayerUpdate.Open.Contains(u.State)).Select(u => u.OrganizationId).Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);
        }

        foreach (var organization in organizations)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(organization);
                await scope.ServiceProvider.GetRequiredService<UpdateQueue>().AdvanceAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                LogOrganizationFailed(error, organization);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The updates of the players could not be read.")]
    private partial void LogRunFailed(Exception error);

    [LoggerMessage(Level = LogLevel.Error, Message = "The updates of the players of the organization {OrganizationId} could not go on.")]
    private partial void LogOrganizationFailed(Exception error, Guid organizationId);
}
