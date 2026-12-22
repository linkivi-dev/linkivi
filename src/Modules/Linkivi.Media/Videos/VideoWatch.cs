using Linkivi.Media.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Linkivi.Media.Videos;

/// <summary>
/// Every minute, sets aside a conversion that no longer moves, so that it does not hold those of the other clients (administration.md,
/// rule 30); every night, deletes the forgotten files of the work folder (rule 31).
/// </summary>
internal sealed partial class VideoWatch(VideoQueue queue, IServiceScopeFactory scopes, TimeProvider clock, ILogger<VideoWatch> logger) : BackgroundService
{
    /// <summary>The hour of the night, on the server's clock.</summary>
    private const int CleaningHour = 3;

    private static readonly TimeSpan Untouched = TimeSpan.FromHours(24);

    private DateOnly? cleaned;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                await CheckAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                LogFailed(error);
            }
        }
    }

    internal async Task CheckAsync(CancellationToken cancellationToken)
    {
        if (queue.Running is { } running && clock.GetUtcNow() - running.AdvancedAt >= IVideoConversions.SetAsideAfter)
        {
            queue.Stop(running.Id, VideoStop.Stuck);
        }

        var now = clock.GetLocalNow();
        var today = DateOnly.FromDateTime(now.DateTime);
        if (now.Hour == CleaningHour && cleaned != today)
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<WorkFiles>().CleanAsync(Untouched, cancellationToken).ConfigureAwait(false);
            cleaned = today;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The conversions could not be watched; tried again in a minute.")]
    private partial void LogFailed(Exception error);
}
