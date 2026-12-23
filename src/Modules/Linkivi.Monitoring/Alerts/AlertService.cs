using System.Data.Common;
using Linkivi.Accounts.Contracts;
using Linkivi.Monitoring.Data;
using Linkivi.Monitoring.Health;
using Linkivi.Notifications.Contracts;
using Linkivi.Ui;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Linkivi.Monitoring.Alerts;

/// <summary>What the window « Alertes » shows.</summary>
public sealed record AlertSettings(string Recipients, IReadOnlySet<AlertKind> Muted);

/// <summary>Follows each problem from its start to its end, and tells the team by e-mail (administration.md, rule 32).</summary>
internal sealed partial class AlertService(MonitoringDbContext db, IEmailSender emails, AlertWriter writer, IAccountDirectory accounts, IConfiguration configuration, TimeProvider clock,
    UnsavedAlerts unsaved, ILogger<AlertService> logger)
{
    private static readonly TimeSpan Remembered = TimeSpan.FromDays(90);

    private string? TeamAddress => configuration["Platform:SuperAdmin:Email"];

    public async Task ReportAsync(HealthSnapshot snapshot, CancellationToken cancellationToken)
    {
        var now = snapshot.At;
        var open = await db.Problems.Where(p => p.ResolvedAt == null).ToListAsync(cancellationToken).ConfigureAwait(false);
        var mails = new List<Func<AlertWriter, (string Subject, string Body)>>();
        var muted = (await SettingsAsync(cancellationToken).ConfigureAwait(false)).Muted;
        foreach (var key in Enum.GetValues<HealthKey>())
        {
            var level = HealthRules.Level(key, snapshot);
            var problem = open.SingleOrDefault(p => p.Key == key);
            if (level >= HealthLevel.Watch)
            {
                problem ??= db.Problems.Add(new ProblemRow { Id = Guid.CreateVersion7(), Key = key, StartedAt = now }).Entity;
                (problem.Level, problem.SeenAt) = (level, now);
                if (AlertRules.KindOf(key) is { } kind && !muted.Contains(kind) && AlertRules.Next(problem, now) != AlertStep.None)
                {
                    (problem.MailedAt, problem.MailedLevel) = (now, level);
                    mails.Add(w => w.Problem(key, snapshot));
                }
            }
            else if (level == HealthLevel.Good && problem is not null && now - problem.SeenAt >= AlertRules.OverAfter)
            {
                problem.ResolvedAt = now;
                if (problem.MailedAt is not null && AlertRules.KindOf(key) is { } told && !muted.Contains(told))
                {
                    var lasted = problem.SeenAt - problem.StartedAt;
                    mails.Add(w => w.Resolved(key, lasted));
                }
            }
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            var forgotten = now - Remembered;
            await db.Problems.Where(p => p.ResolvedAt < forgotten).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (error is DbUpdateException or DbException)
        {
            LogNotKept(error);
            if (mails.Count > 0 && !unsaved.MayTell(now))
            {
                return;
            }
        }

        await SendAsync(mails, null, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>When the last problem ended; null when none is known.</summary>
    public Task<DateTimeOffset?> LastEndAsync(CancellationToken cancellationToken = default) => db.Problems.MaxAsync(p => p.ResolvedAt, cancellationToken);

    public async Task<AlertSettings> SettingsAsync(CancellationToken cancellationToken = default)
    {
        var row = await db.Settings.AsNoTracking().SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return new AlertSettings(row?.Recipients ?? TeamAddress ?? "", AlertRules.Muted(row?.Muted ?? ""));
    }

    /// <summary>False when an address cannot be read: nothing is saved.</summary>
    public async Task<bool> SaveAsync(string? recipients, IEnumerable<AlertKind> on, CancellationToken cancellationToken = default)
    {
        if (AlertRules.Addresses(recipients) is not { } addresses || string.Join(", ", addresses) is not { Length: <= WatchSettings.RecipientsMaxLength } kept)
        {
            return false;
        }

        var row = await RowAsync(cancellationToken).ConfigureAwait(false);
        row.Recipients = kept;
        row.Muted = string.Join(',', Enum.GetValues<AlertKind>().Except(on));
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>« Envoyer une alerte de test », to the addresses typed, saving nothing; false when one cannot be read.</summary>
    public async Task<bool> TestAsync(string? recipients, CancellationToken cancellationToken = default)
    {
        if (AlertRules.Addresses(recipients) is not { } addresses)
        {
            return false;
        }

        await SendAsync([w => w.Test()], addresses, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>« Noter une copie »; false for a day to come.</summary>
    public async Task<bool> NoteCopyAsync(DateOnly day, CancellationToken cancellationToken = default)
    {
        if (day > DateOnly.FromDateTime(clock.GetLocalNow().DateTime))
        {
            return false;
        }

        (await RowAsync(cancellationToken).ConfigureAwait(false)).CopiedOn = day;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The problems of the server could not be kept in the database.")]
    private partial void LogNotKept(Exception error);

    private async Task<WatchSettings> RowAsync(CancellationToken cancellationToken) =>
        await db.Settings.SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) ?? db.Settings.Add(new WatchSettings()).Entity;

    private async Task SendAsync(
        List<Func<AlertWriter, (string Subject, string Body)>> mails, IReadOnlyList<string>? addresses, CancellationToken cancellationToken)
    {
        addresses ??= mails.Count == 0 ? [] : AlertRules.Addresses((await SettingsAsync(cancellationToken).ConfigureAwait(false)).Recipients) ?? [];
        if (mails.Count == 0 || addresses.Count == 0)
        {
            return;
        }

        var team = TeamAddress is { Length: > 0 } address ? await accounts.FindByEmailAsync(address, cancellationToken).ConfigureAwait(false) : null;
        writer.Language = team?.Language ?? configuration["Platform:SuperAdmin:Language"] ?? Cultures.Default;
        foreach (var (subject, body) in mails.Select(write => write(writer)))
        {
            foreach (var to in addresses)
            {
                await emails.SendAsync(new EmailMessage(to, subject, body) { IsAlert = true }, cancellationToken).ConfigureAwait(false);
            }
        }
    }
}
