using System.Data.Common;
using System.Diagnostics;
using Linkivi.Media.Contracts;
using Linkivi.Monitoring.Alerts;
using Linkivi.Monitoring.Application;
using Linkivi.Monitoring.Data;
using Linkivi.Monitoring.Deploy;
using Linkivi.Monitoring.Errors;
using Linkivi.Monitoring.Probes;
using Linkivi.Organizations.Contracts;
using Linkivi.Ui;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Linkivi.Monitoring.Health;

/// <summary>
/// One check: reads the server, the database and the conversions, keeps the day's disk, then hands the problems to <see cref="AlertService"/>.
/// The last one is kept in memory for the page, the menu and « /health/server ».
/// </summary>
internal sealed partial class HealthChecker(IServiceScopeFactory scopes, IServerProbe probe, IServerCommands commands, NpgsqlDataSource database, TimeProvider clock, ILogger<HealthChecker> logger) : IConsoleProblems, IDisposable
{
    /// <summary>Without a check for this long, the watch itself no longer works.</summary>
    public static readonly TimeSpan SilentAfter = TimeSpan.FromMinutes(10);

    private static readonly TimeSpan DiskMemory = TimeSpan.FromDays(30);

    private readonly SemaphoreSlim one = new(1);
    private readonly DateTimeOffset startedAt = clock.GetUtcNow();

    public HealthSnapshot? Last { get; private set; }

    public DateTimeOffset StartedAt => startedAt;

    public int Count => Last is { } last ? HealthRules.Points(last).Count(p => p.Level == HealthLevel.Problem) : 0;

    /// <summary>For the watch from outside: false on a red light, or when nothing was checked lately.</summary>
    public bool Healthy => Count == 0 && clock.GetUtcNow() - (Last?.At ?? startedAt) < SilentAfter;

    public async Task<HealthSnapshot> CheckAsync(bool fresh, CancellationToken cancellationToken = default)
    {
        await one.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<MonitoringDbContext>();
            var server = await probe.ReadAsync(fresh, cancellationToken).ConfigureAwait(false);
            var conversions = await scope.ServiceProvider.GetRequiredService<IVideoConversions>().ReadAsync(cancellationToken).ConfigureAwait(false);
            var application = await scope.ServiceProvider.GetRequiredService<ApplicationProbe>().ReadAsync(fresh, cancellationToken).ConfigureAwait(false);
            var clients = await scope.ServiceProvider.GetRequiredService<IOrganizationDirectory>()
                .NamesAsync([.. conversions.Videos.Select(v => v.OrganizationId).Distinct()], cancellationToken).ConfigureAwait(false);
            var copied = await db.Settings.Select(s => s.CopiedOn).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
            int? full = null;
            try
            {
                full = server.Disk is { } disk ? await DaysToFullAsync(db, disk, cancellationToken).ConfigureAwait(false) : null;
            }
            catch (Exception error) when (error is DbUpdateException or DbException)
            {
                // A full disk refuses to write: it is the very time to go on and tell it.
                LogNotKept(error);
            }

            await KeepErrorsAsync(cancellationToken).ConfigureAwait(false);
            var snapshot = new HealthSnapshot(
                clock.GetUtcNow(), server, await DatabaseAsync(cancellationToken).ConfigureAwait(false), application, conversions, clients, copied, full, commands.Last());
            Last = snapshot;
            await scope.ServiceProvider.GetRequiredService<AlertService>().ReportAsync(snapshot, cancellationToken).ConfigureAwait(false);
            return snapshot;
        }
        finally
        {
            one.Release();
        }
    }

    public void Dispose() => one.Dispose();

    [LoggerMessage(Level = LogLevel.Warning, Message = "The disk of the day could not be kept.")]
    private partial void LogNotKept(Exception error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The last errors could not be kept; tried again at the next check.")]
    private partial void LogErrorsNotKept(Exception error);

    /// <summary>On a context of its own: an error refused by the database must not stop the alerts.</summary>
    private async Task KeepErrorsAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ErrorBook>().KeepAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (error is DbUpdateException or DbException)
        {
            LogErrorsNotKept(error);
        }
    }

    private async Task<int?> DaysToFullAsync(MonitoringDbContext db, DiskReading disk, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var oldest = today.AddDays(-(int)DiskMemory.TotalDays);
        await db.DiskDays.Where(d => d.Day < oldest).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        var days = await db.DiskDays.ToListAsync(cancellationToken).ConfigureAwait(false);
        if (days.SingleOrDefault(d => d.Day == today) is { } known)
        {
            known.UsedBytes = disk.Used;
        }
        else
        {
            days.Add(db.DiskDays.Add(new DiskDay { Day = today, UsedBytes = disk.Used }).Entity);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return HealthRules.DaysToFull([.. days.Select(d => (d.Day, d.UsedBytes))], disk.Free);
    }

    private async Task<DatabaseReading> DatabaseAsync(CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        var before = Stopwatch.GetTimestamp();
        await using (var ping = new NpgsqlCommand("SELECT 1", connection))
        {
            await ping.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        }

        var took = Stopwatch.GetElapsedTime(before);
        await using var size = new NpgsqlCommand("SELECT pg_database_size(current_database())", connection);
        var bytes = (long)(await size.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false))!;
        return new DatabaseReading(connection.PostgreSqlVersion.ToString(), took.TotalMilliseconds, bytes);
    }
}

/// <summary>Runs <see cref="HealthChecker"/> every minute (ADR 0047).</summary>
internal sealed partial class HealthWatch(HealthChecker checker, IOptions<MonitoringOptions> options, TimeProvider clock, ILogger<HealthWatch> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Watch)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), clock);
        do
        {
            try
            {
                await checker.CheckAsync(fresh: false, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                LogFailed(error);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The server could not be checked; tried again in a minute.")]
    private partial void LogFailed(Exception error);
}
