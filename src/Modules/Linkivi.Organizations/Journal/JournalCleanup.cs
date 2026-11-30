using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Linkivi.Organizations.Journal;

/// <summary>Erases journal lines older than twelve months, once a day, for every organization.</summary>
internal sealed partial class JournalCleanup(IServiceScopeFactory scopes, TimeProvider clock, ILogger<JournalCleanup> logger) : BackgroundService
{
    public static async Task<int> PurgeAsync(OrganizationsDbContext db, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        var limit = now - JournalEntry.KeptFor;
        return await db.JournalEntries.IgnoreQueryFilters().Where(e => e.At < limit)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromDays(1), clock);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var erased = await PurgeAsync(scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>(), clock.GetUtcNow(), stoppingToken).ConfigureAwait(false);
                LogErased(erased);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                LogFailed(error);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Journal: {Count} lines older than twelve months erased.")]
    private partial void LogErased(int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Journal cleanup failed; it runs again tomorrow.")]
    private partial void LogFailed(Exception error);
}
