using System.Threading.Channels;
using Linkivi.Accounts.Contracts;
using Linkivi.Canva.Contracts;
using Linkivi.Media.Contracts;
using Linkivi.Modularity;
using Linkivi.Organizations.Contracts;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Linkivi.Canva;

/// <summary>The exports waiting, done one at a time.</summary>
internal sealed class CanvaExportQueue
{
    private readonly Channel<Guid> waiting = Channel.CreateUnbounded<Guid>();

    public ChannelReader<Guid> Reader => waiting.Reader;

    public void Enqueue(Guid exportId) => waiting.Writer.TryWrite(exportId);
}

/// <summary>
/// Exports the designs in the background (applications.md, rule 89; ADR 0036), each in a scope of its own, as the member who asked for it with
/// the rights they have now (ADR 0017). Exports cut short by a restart start again.
/// </summary>
internal sealed partial class CanvaExportWorker(CanvaExportQueue queue, IServiceScopeFactory scopes, LibraryCopyRuns runs, ILogger<CanvaExportWorker> logger) : BackgroundService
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
            using var run = runs.Begin(id, stoppingToken);
            try
            {
                await RunAsync(id, run.Token).ConfigureAwait(false);
                if (!run.TryEnd())
                {
                    await ForgetAsync(id, stoppingToken).ConfigureAwait(false);
                }
            }
            catch (Exception) when (run.Cancelled && !stoppingToken.IsCancellationRequested)
            {
                await ForgetAsync(id, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                LogFailed(logger, error, id);
                await GiveUpAsync(id, stoppingToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>« Annuler » (medias.md, rule 26): the copy and what it brought go.</summary>
    private async Task ForgetAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await CanvaLibraryCopies.ForgetAsync(scope.ServiceProvider, id, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested)
        {
            LogFailed(logger, error, id);
        }
    }

    private async Task ResumeAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var waiting = await scope.ServiceProvider.GetRequiredService<CanvaDbContext>().Exports.IgnoreQueryFilters()
            .Where(e => e.State == CanvaExportState.Waiting || e.State == CanvaExportState.Running)
            .OrderBy(e => e.RequestedAt).Select(e => e.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
        waiting.ForEach(queue.Enqueue);
    }

    private async Task RunAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var export = await services.GetRequiredService<CanvaDbContext>().Exports.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.Id == id && (e.State == CanvaExportState.Waiting || e.State == CanvaExportState.Running))
            .Select(e => new { e.OrganizationId, e.RequestedBy }).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (export is null)
        {
            return;
        }

        var run = services.GetRequiredService<CanvaExportRun>();
        if (!await services.GetRequiredService<IActingPerson>().EnterAsync(export.RequestedBy, export.OrganizationId, cancellationToken).ConfigureAwait(false)
            || await services.GetRequiredService<IOffers>().CurrentAsync(cancellationToken).ConfigureAwait(false) is { Suspended: true }
            || !await services.GetRequiredService<IInstalledApplications>().IsOnAsync(IInstalledApplications.Canva, cancellationToken).ConfigureAwait(false))
        {
            services.GetRequiredService<CurrentOrganization>().Enter(export.OrganizationId);
            await run.FailAsync(id, CanvaExportProblem.Refused, cancellationToken).ConfigureAwait(false);
            return;
        }

        await run.ExportAsync(id, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>An export stopped by an error nobody expected: marked failed, so its row stops saying « Préparation » and a restart does not run it again.</summary>
    private async Task GiveUpAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var services = scope.ServiceProvider;
            var organization = await services.GetRequiredService<CanvaDbContext>().Exports.IgnoreQueryFilters().Where(e => e.Id == id)
                .Select(e => (Guid?)e.OrganizationId).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
            if (organization is { } inside)
            {
                services.GetRequiredService<CurrentOrganization>().Enter(inside);
                await services.GetRequiredService<CanvaExportRun>().FailAsync(id, CanvaExportProblem.Refused, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested)
        {
            LogFailed(logger, error, id);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The Canva exports left by a restart could not be read.")]
    private static partial void LogResumeFailed(ILogger logger, Exception error);

    [LoggerMessage(Level = LogLevel.Error, Message = "The Canva export {ExportId} failed.")]
    private static partial void LogFailed(ILogger logger, Exception error, Guid exportId);
}
