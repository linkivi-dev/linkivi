using System.Threading.Channels;
using Linkivi.Accounts.Contracts;
using Linkivi.Immich.Contracts;
using Linkivi.Media.Contracts;
using Linkivi.Modularity;
using Linkivi.Organizations.Contracts;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Linkivi.Immich;

/// <summary>The copies into the library waiting, in a line of their own: a whole album being copied for a list never holds them up.</summary>
internal sealed class ImmichLibraryCopyQueue
{
    private readonly Channel<Guid> waiting = Channel.CreateUnbounded<Guid>();

    public ChannelReader<Guid> Reader => waiting.Reader;

    public void Enqueue(Guid copyId) => waiting.Writer.TryWrite(copyId);
}

/// <summary>
/// Copies photos and videos into the library in the background (medias.md, rules 24 and 26), one at a time, each in a scope of its own, as the
/// member who asked for it with the rights they have now (ADR 0017). Copies cut short by a restart start again.
/// </summary>
internal sealed partial class ImmichLibraryCopyWorker(
    ImmichLibraryCopyQueue queue, IServiceScopeFactory scopes, LibraryCopyRuns runs, ILogger<ImmichLibraryCopyWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var waiting = await scope.ServiceProvider.GetRequiredService<ImmichDbContext>().LibraryCopies.IgnoreQueryFilters()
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
            using var run = runs.Begin(id, stoppingToken);
            try
            {
                await RunAsync(id, run.Token).ConfigureAwait(false);
                if (!run.TryEnd())
                {
                    await EndAsync(id, ImmichLibraryCopies.ForgetAsync, stoppingToken).ConfigureAwait(false);
                }
            }
            catch (Exception) when (run.Cancelled && !stoppingToken.IsCancellationRequested)
            {
                await EndAsync(id, ImmichLibraryCopies.ForgetAsync, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                LogFailed(logger, error, id);
                await EndAsync(id, FailAsync, stoppingToken).ConfigureAwait(false);
            }
        }
    }

    private async Task RunAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var copy = await services.GetRequiredService<ImmichDbContext>().LibraryCopies.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.Id == id && (c.State == ImmichCopyState.Waiting || c.State == ImmichCopyState.Running))
            .Select(c => new { c.OrganizationId, c.RequestedBy }).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (copy is null)
        {
            return;
        }

        if (!await services.GetRequiredService<IActingPerson>().EnterAsync(copy.RequestedBy, copy.OrganizationId, cancellationToken).ConfigureAwait(false)
            || services.GetRequiredService<ISignedInPerson>().Organization?.CanEdit != true
            || await services.GetRequiredService<IOffers>().CurrentAsync(cancellationToken).ConfigureAwait(false) is { Suspended: true }
            || !await services.GetRequiredService<IInstalledApplications>().IsOnAsync(IInstalledApplications.Immich, cancellationToken).ConfigureAwait(false))
        {
            await FailAsync(services, id, cancellationToken).ConfigureAwait(false);
            return;
        }

        await services.GetRequiredService<ImmichLibraryCopyRun>().CopyAsync(id, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>A copy that stopped before its end, in a new scope.</summary>
    private async Task EndAsync(Guid id, Func<IServiceProvider, Guid, CancellationToken, Task> end, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await end(scope.ServiceProvider, id, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested)
        {
            LogFailed(logger, error, id);
        }
    }

    private static async Task FailAsync(IServiceProvider services, Guid id, CancellationToken cancellationToken)
    {
        var organization = await services.GetRequiredService<ImmichDbContext>().LibraryCopies.IgnoreQueryFilters().Where(c => c.Id == id)
            .Select(c => (Guid?)c.OrganizationId).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (organization is { } inside)
        {
            services.GetRequiredService<CurrentOrganization>().Enter(inside);
            await services.GetRequiredService<ImmichLibraryCopyRun>().FailAsync(id, cancellationToken).ConfigureAwait(false);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The Immich copies into the library left by a restart could not be read.")]
    private static partial void LogResumeFailed(ILogger logger, Exception error);

    [LoggerMessage(Level = LogLevel.Error, Message = "The Immich copy {CopyId} into the library failed.")]
    private static partial void LogFailed(ILogger logger, Exception error, Guid copyId);
}
