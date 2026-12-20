using System.Threading.Channels;
using Linkivi.Accounts.Contracts;
using Linkivi.Immich.Contracts;
using Linkivi.Modularity;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Linkivi.Immich;

/// <summary>The copies waiting, done one at a time.</summary>
internal sealed class ImmichCopyQueue
{
    private readonly Channel<Guid> waiting = Channel.CreateUnbounded<Guid>();

    public ChannelReader<Guid> Reader => waiting.Reader;

    public void Enqueue(Guid copyId) => waiting.Writer.TryWrite(copyId);
}

/// <summary>
/// Copies the albums in the background (applications.md, rule 112; ADR 0039), each in a scope of its own, as the member who asked for it with
/// the rights they have now (ADR 0017). Copies cut short by a restart start again.
/// </summary>
internal sealed partial class ImmichCopyWorker(ImmichCopyQueue queue, IServiceScopeFactory scopes, ILogger<ImmichCopyWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var waiting = await scope.ServiceProvider.GetRequiredService<ImmichDbContext>().Copies.IgnoreQueryFilters()
                .Where(c => c.State == ImmichCopyState.Waiting || c.State == ImmichCopyState.Running)
                .OrderBy(c => c.RequestedAt).Select(c => c.Id).ToListAsync(stoppingToken).ConfigureAwait(false);
            waiting.ForEach(queue.Enqueue);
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

    private async Task RunAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var copy = await services.GetRequiredService<ImmichDbContext>().Copies.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.Id == id && (c.State == ImmichCopyState.Waiting || c.State == ImmichCopyState.Running))
            .Select(c => new { c.OrganizationId, c.RequestedBy }).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (copy is null)
        {
            return;
        }

        var run = services.GetRequiredService<ImmichCopyRun>();
        if (!await services.GetRequiredService<IActingPerson>().EnterAsync(copy.RequestedBy, copy.OrganizationId, cancellationToken).ConfigureAwait(false)
            || services.GetRequiredService<ISignedInPerson>().Organization?.CanEdit != true
            || await services.GetRequiredService<IOffers>().CurrentAsync(cancellationToken).ConfigureAwait(false) is { Suspended: true }
            || !await services.GetRequiredService<Linkivi.Playlists.Contracts.IInstalledApplications>()
                .IsOnAsync(Linkivi.Playlists.Contracts.IInstalledApplications.Immich, cancellationToken).ConfigureAwait(false))
        {
            services.GetRequiredService<CurrentOrganization>().Enter(copy.OrganizationId);
            await FailAsync(services, id, cancellationToken).ConfigureAwait(false);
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
            var organization = await services.GetRequiredService<ImmichDbContext>().Copies.IgnoreQueryFilters().Where(c => c.Id == id)
                .Select(c => (Guid?)c.OrganizationId).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
            if (organization is { } inside)
            {
                services.GetRequiredService<CurrentOrganization>().Enter(inside);
                await FailAsync(services, id, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested)
        {
            LogFailed(logger, error, id);
        }
    }

    private static async Task FailAsync(IServiceProvider services, Guid id, CancellationToken cancellationToken)
    {
        if (await services.GetRequiredService<ImmichDbContext>().Copies.SingleOrDefaultAsync(c => c.Id == id, cancellationToken).ConfigureAwait(false) is { } copy)
        {
            await services.GetRequiredService<ImmichCopyRun>().FailAsync(copy, ImmichCopyProblem.Refused, cancellationToken).ConfigureAwait(false);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The Immich copies left by a restart could not be read.")]
    private static partial void LogResumeFailed(ILogger logger, Exception error);

    [LoggerMessage(Level = LogLevel.Error, Message = "The Immich copy {CopyId} failed.")]
    private static partial void LogFailed(ILogger logger, Exception error, Guid copyId);
}
