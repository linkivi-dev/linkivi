using Linkivi.Accounts.Contracts;
using Linkivi.Modularity;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Linkivi.Screens;

/// <summary>
/// Publishes the scheduled publications whose moment has come (spec ecrans.md, rules 27 and 28; ADR 0017): each one
/// in a scope of its own, as its author with the rights they have now. A moment missed while the server was stopped
/// is caught up at the next start; a publication refused because a screen changed meanwhile is tried again.
/// </summary>
internal sealed partial class ScheduledPublisher(IServiceScopeFactory scopes, TimeProvider clock, ILogger<ScheduledPublisher> logger) : BackgroundService
{
    public static readonly TimeSpan Every = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Every, clock);
        do
        {
            try
            {
                await RunDueAsync(clock.GetUtcNow(), stoppingToken).ConfigureAwait(false);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                LogRunFailed(error);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    /// <summary>Publishes every planned publication due at <paramref name="now"/>, in every organization; returns how many were handled.</summary>
    public async Task<int> RunDueAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        List<Due> due;
        await using (var scope = scopes.CreateAsyncScope())
        {
            due = await scope.ServiceProvider.GetRequiredService<ScreensDbContext>().Publications.IgnoreQueryFilters().AsNoTracking()
                .Where(p => p.State == PublicationState.Planned && p.At <= now).OrderBy(p => p.At)
                .Select(p => new Due(p.Id, p.OrganizationId, p.CreatedBy)).ToListAsync(cancellationToken).ConfigureAwait(false);
        }

        foreach (var publication in due)
        {
            try
            {
                await RunAsync(publication, now, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                LogPublicationFailed(error, publication.Id);
            }
        }

        return due.Count;
    }

    /// <summary>A suspended organization publishes nothing: its publications wait for the reactivation (facturation.md, rule 4).</summary>
    private async Task RunAsync(Due due, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var scheduling = services.GetRequiredService<ScreenScheduling>();
        if (!await services.GetRequiredService<IActingPerson>().EnterAsync(due.Author, due.Organization, cancellationToken).ConfigureAwait(false))
        {
            services.GetRequiredService<CurrentOrganization>().Enter(due.Organization);
            await scheduling.FailAsync(due.Id, PublicationFailure.NotAllowed, null, now, cancellationToken).ConfigureAwait(false);
            return;
        }

        if (await services.GetRequiredService<IOffers>().CurrentAsync(cancellationToken).ConfigureAwait(false) is { Suspended: true })
        {
            return;
        }

        var result = await services.GetRequiredService<ScreenPublishing>().PublishScheduledAsync(due.Id, now, cancellationToken).ConfigureAwait(false);
        switch (result.Outcome)
        {
            case ScreenOutcome.NotAllowed:
                await scheduling.FailAsync(due.Id, PublicationFailure.NotAllowed, null, now, cancellationToken).ConfigureAwait(false);
                break;
            case ScreenOutcome.OutOfScope:
                await scheduling.FailAsync(due.Id, PublicationFailure.OutOfScope, result.Outside, now, cancellationToken).ConfigureAwait(false);
                break;
        }
    }

    private sealed record Due(Guid Id, Guid Organization, Guid Author);

    [LoggerMessage(Level = LogLevel.Error, Message = "The scheduled publications could not be read.")]
    private partial void LogRunFailed(Exception error);

    [LoggerMessage(Level = LogLevel.Error, Message = "The scheduled publication {PublicationId} failed.")]
    private partial void LogPublicationFailed(Exception error, Guid publicationId);
}
