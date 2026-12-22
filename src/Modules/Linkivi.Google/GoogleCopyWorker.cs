using System.Threading.Channels;
using Linkivi.Accounts.Contracts;
using Linkivi.Google.Contracts;
using Linkivi.Modularity;
using Linkivi.Organizations.Contracts;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Linkivi.Google;

/// <summary>The copies waiting, done one at a time.</summary>
internal sealed class GoogleCopyQueue
{
    private readonly Channel<Guid> waiting = Channel.CreateUnbounded<Guid>();

    public ChannelReader<Guid> Reader => waiting.Reader;

    public void Enqueue(Guid copyId) => waiting.Writer.TryWrite(copyId);
}

/// <summary>
/// Copies the presentations and the documents in the background (applications.md, rules 123 and 129; ADR 0043), each in a scope of its own, as the member who asked for it with
/// the rights they have now (ADR 0017). Copies cut short by a restart start again.
/// </summary>
internal sealed partial class GoogleCopyWorker(GoogleCopyQueue queue, IServiceScopeFactory scopes, ILogger<GoogleCopyWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await ResumeAsync(stoppingToken).ConfigureAwait(false);
        }
        catch (Exception error) when (!stoppingToken.IsCancellationRequested)
        {
            LogResumeFailed(logger, error);
        }

        await foreach (var id in queue.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                await RunAsync(id, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                LogFailed(logger, error, id);
                await GiveUpAsync(id, stoppingToken).ConfigureAwait(false);
            }
        }
    }

    private async Task ResumeAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var waiting = await scope.ServiceProvider.GetRequiredService<GoogleDbContext>().Copies.IgnoreQueryFilters()
            .Where(e => e.State == GoogleCopyState.Waiting || e.State == GoogleCopyState.Running)
            .OrderBy(e => e.RequestedAt).Select(e => e.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
        waiting.ForEach(queue.Enqueue);
    }

    private async Task RunAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var copy = await services.GetRequiredService<GoogleDbContext>().Copies.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.Id == id && (e.State == GoogleCopyState.Waiting || e.State == GoogleCopyState.Running))
            .Select(e => new { e.OrganizationId, e.RequestedBy, e.Kind }).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (copy is null)
        {
            return;
        }

        var run = services.GetRequiredService<GoogleCopyRun>();
        if (!await services.GetRequiredService<IActingPerson>().EnterAsync(copy.RequestedBy, copy.OrganizationId, cancellationToken).ConfigureAwait(false)
            || await services.GetRequiredService<IOffers>().CurrentAsync(cancellationToken).ConfigureAwait(false) is { Suspended: true }
            || !await services.GetRequiredService<IInstalledApplications>().IsOnAsync(GoogleApplications.Of(copy.Kind), cancellationToken).ConfigureAwait(false))
        {
            services.GetRequiredService<CurrentOrganization>().Enter(copy.OrganizationId);
            await run.FailAsync(id, GoogleCopyProblem.Refused, cancellationToken).ConfigureAwait(false);
            return;
        }

        await run.CopyAsync(id, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>A copy stopped by an error nobody expected: marked failed, so its row stops saying « Préparation » and a restart does not run it again.</summary>
    private async Task GiveUpAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var services = scope.ServiceProvider;
            var organization = await services.GetRequiredService<GoogleDbContext>().Copies.IgnoreQueryFilters().Where(e => e.Id == id)
                .Select(e => (Guid?)e.OrganizationId).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
            if (organization is { } inside)
            {
                services.GetRequiredService<CurrentOrganization>().Enter(inside);
                await services.GetRequiredService<GoogleCopyRun>().FailAsync(id, GoogleCopyProblem.Refused, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested)
        {
            LogFailed(logger, error, id);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The Google copies left by a restart could not be read.")]
    private static partial void LogResumeFailed(ILogger logger, Exception error);

    [LoggerMessage(Level = LogLevel.Error, Message = "The Google copy {CopyId} failed.")]
    private static partial void LogFailed(ILogger logger, Exception error, Guid copyId);
}
