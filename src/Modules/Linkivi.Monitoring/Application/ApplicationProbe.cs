using Linkivi.Integrations.Contracts;
using Linkivi.Monitoring.Data;
using Linkivi.Monitoring.Health;
using Linkivi.Notifications.Contracts;
using Linkivi.Screens.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Monitoring.Application;

/// <summary>What one check leaves to the next.</summary>
internal sealed class ApplicationMemory
{
    /// <summary>Kept an hour.</summary>
    public (PaymentNotices? Value, DateTimeOffset Until) Payments { get; set; }

    /// <summary>When many screens were lost at once: they stay counted from there until they come back.</summary>
    public DateTimeOffset? LostSince { get; set; }

    /// <summary>Whether <see cref="LostSince"/> was taken back from the database after a start.</summary>
    public bool Resumed { get; set; }
}

/// <summary>Reads what the clients use through the contracts of the other modules (administration.md, rule 34).</summary>
internal sealed class ApplicationProbe(
    IScreenPulse screens, IEmailPulse emails, IPaymentWatch payments, IMediaStoreKeys store, CallWatch calls, ApplicationMemory memory, HealthChecker checker, MonitoringDbContext db, TimeProvider clock)
{
    private static readonly TimeSpan PaymentsLife = TimeSpan.FromHours(1);

    public async Task<ApplicationReading> ReadAsync(bool fresh, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        if (fresh || now >= memory.Payments.Until)
        {
            memory.Payments = (await payments.ReadAsync(cancellationToken).ConfigureAwait(false), now + PaymentsLife);
        }

        var plugged = await store.GetAsync(cancellationToken).ConfigureAwait(false);
        calls.WatchStore(plugged?.Address);
        return new ApplicationReading(
            await ScreensAsync(now, cancellationToken).ConfigureAwait(false),
            await emails.ReadAsync(cancellationToken).ConfigureAwait(false),
            memory.Payments.Value, plugged is not null, calls.Calls,
            Settling: now - checker.StartedAt < HealthRules.LostWindow);
    }

    private async Task<ScreenPulse> ScreensAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var reach = IScreenCensus.OfflineAfter + HealthRules.LostWindow;
        if (!memory.Resumed)
        {
            var started = await db.Problems.Where(p => p.Key == HealthKey.Screens && p.ResolvedAt == null).Select(p => (DateTimeOffset?)p.StartedAt)
                .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
            (memory.LostSince, memory.Resumed) = (started - reach, true);
        }

        var since = memory.LostSince ?? now - reach;
        var read = await screens.ReadAsync(since, cancellationToken).ConfigureAwait(false);
        if (now - checker.StartedAt >= HealthRules.LostWindow)
        {
            memory.LostSince = HealthRules.ManyLost(read) ? since : null;
        }

        return read;
    }
}
