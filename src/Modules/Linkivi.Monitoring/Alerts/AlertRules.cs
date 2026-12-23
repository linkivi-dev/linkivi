using Linkivi.Monitoring.Data;
using Linkivi.Monitoring.Health;

namespace Linkivi.Monitoring.Alerts;

/// <summary>What an alert is about, each with its switch in the window « Alertes » (administration.md, rule 32).</summary>
public enum AlertKind
{
    Disk,
    Backup,
    Conversion,
    Web,
    Application,
}

internal enum AlertStep
{
    None,
    Tell,
    TellAgain,
}

/// <summary>When an e-mail leaves (administration.md, rule 32): once for a problem, again when it gets worse or, red, each day it lasts.</summary>
internal static class AlertRules
{
    public static readonly TimeSpan RemindAfter = TimeSpan.FromDays(1);

    /// <summary>A problem no longer seen for this long is over: one that comes and goes sends no e-mail each time.</summary>
    public static readonly TimeSpan OverAfter = TimeSpan.FromMinutes(5);

    /// <summary>The kind of a light; null for those that only show on the page.</summary>
    public static AlertKind? KindOf(HealthKey key) => key switch
    {
        HealthKey.Disk => AlertKind.Disk,
        HealthKey.Backup => AlertKind.Backup,
        HealthKey.Conversion => AlertKind.Conversion,
        HealthKey.Caddy or HealthKey.Certificates => AlertKind.Web,
        HealthKey.Screens or HealthKey.Emails or HealthKey.Payments
            or HealthKey.ObjectStorage or HealthKey.Canva or HealthKey.Google or HealthKey.Weather or HealthKey.Deployment => AlertKind.Application,
        _ => null,
    };

    public static AlertStep Next(ProblemRow problem, DateTimeOffset now) =>
        problem.MailedAt is not { } mailed || problem.Level > problem.MailedLevel ? AlertStep.Tell
        : problem.Level == HealthLevel.Problem && now - mailed >= RemindAfter ? AlertStep.TellAgain
        : AlertStep.None;

    public static IReadOnlySet<AlertKind> Muted(string muted) =>
        muted.Split(',', StringSplitOptions.RemoveEmptyEntries).Where(k => Enum.TryParse<AlertKind>(k, out _)).Select(Enum.Parse<AlertKind>).ToHashSet();

    /// <summary>The addresses of « a@x.ch, b@y.ch »; null when one of them is not an address, or none is given.</summary>
    public static IReadOnlyList<string>? Addresses(string? text)
    {
        var all = (text ?? "").Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return all.Count > 0 && all.TrueForAll(a => System.Net.Mail.MailAddress.TryCreate(a, out var read) && read.Address == a && read.Host.Contains('.', StringComparison.Ordinal))
            ? all
            : null;
    }
}

/// <summary>When the database refuses to write, what was told is not kept: at most one round of alerts leaves a day.</summary>
internal sealed class UnsavedAlerts
{
    private readonly Lock gate = new();
    private DateTimeOffset? told;

    public bool MayTell(DateTimeOffset now)
    {
        lock (gate)
        {
            if (told is { } last && now - last < AlertRules.RemindAfter)
            {
                return false;
            }

            told = now;
            return true;
        }
    }
}
