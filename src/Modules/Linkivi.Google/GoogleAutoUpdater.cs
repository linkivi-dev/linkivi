using Linkivi.Accounts.Contracts;
using Linkivi.Google.Contracts;
using Linkivi.Organizations.Contracts;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Linkivi.Google;

/// <summary>
/// « Mise à jour automatique » (applications.md, rule 124; ADR 0043): every minute (<see cref="GoogleOptions.FollowMinutes"/>), for each company whose Google account can be read and that
/// did not turn it off, the module that keeps the contents copies again the files changed in Google, in a scope of its own, as the member
/// who connected the account, with the rights they have now (ADR 0017). Each file is read at most every 10 minutes
/// (<see cref="GoogleFileChecker"/>).
/// </summary>
internal sealed partial class GoogleAutoUpdater(
    IServiceScopeFactory scopes, IOptions<GoogleOptions> options, TimeProvider clock, ILogger<GoogleAutoUpdater> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (options.Value.FollowMinutes <= 0)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(options.Value.FollowMinutes), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                await RunAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                LogRunFailed(logger, error);
            }
        }
    }

    /// <summary>Follows Google for every company that has it on; returns how many companies were followed.</summary>
    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        List<(Guid Organization, Guid ConnectedBy)> followed;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GoogleDbContext>();
            var off = db.Preferences.IgnoreQueryFilters().Where(p => !p.AutoUpdate).Select(p => p.OrganizationId);
            followed = (await db.Accounts.IgnoreQueryFilters().AsNoTracking().Where(a => a.LostAt == null && !off.Contains(a.OrganizationId))
                .Select(a => new { a.OrganizationId, a.ConnectedBy }).ToListAsync(cancellationToken).ConfigureAwait(false))
                .Select(a => (a.OrganizationId, a.ConnectedBy)).ToList();
        }

        var count = 0;
        foreach (var (organization, member) in followed)
        {
            try
            {
                count += await FollowAsync(organization, member, cancellationToken).ConfigureAwait(false) ? 1 : 0;
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                LogFollowFailed(logger, error, organization);
            }
        }

        return count;
    }

    /// <summary>Nothing for a suspended company, Google turned off, or a member who is no longer an owner or an administrator there.</summary>
    private async Task<bool> FollowAsync(Guid organization, Guid member, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        if (!await services.GetRequiredService<IActingPerson>().EnterAsync(member, organization, cancellationToken).ConfigureAwait(false)
            || services.GetRequiredService<ISignedInPerson>().Organization?.CanEdit != true
            || await services.GetRequiredService<IOffers>().CurrentAsync(cancellationToken).ConfigureAwait(false) is { Suspended: true }
            || !await services.GetRequiredService<IInstalledApplications>().IsOnAsync(IInstalledApplications.GoogleSlides, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        foreach (var follower in services.GetServices<IGoogleFollower>())
        {
            await follower.FollowAsync(cancellationToken).ConfigureAwait(false);
        }

        return true;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The Google accounts to follow could not be read.")]
    private static partial void LogRunFailed(ILogger logger, Exception error);

    [LoggerMessage(Level = LogLevel.Error, Message = "Following Google failed for the organization {OrganizationId}.")]
    private static partial void LogFollowFailed(ILogger logger, Exception error, Guid organizationId);
}
