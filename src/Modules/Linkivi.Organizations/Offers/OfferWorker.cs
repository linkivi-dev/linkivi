using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Linkivi.Organizations.Offers;

/// <summary>Runs <see cref="OfferLifecycle"/> every five minutes, for every organization (ADR 0033).</summary>
internal sealed partial class OfferWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<OfferWorker> logger) : BackgroundService
{
    public static readonly TimeSpan Every = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Every, clock);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await OfferLifecycle.RunAsync(scope.ServiceProvider, clock.GetUtcNow(), stoppingToken).ConfigureAwait(false);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                LogFailed(error);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Offers: the end of Free could not be handled; it runs again in five minutes.")]
    private partial void LogFailed(Exception error);
}
