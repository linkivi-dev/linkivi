using Linkivi.Media.Contracts;
using Linkivi.Monitoring.Probes;

namespace Linkivi.Monitoring.Health;

/// <summary>The lights of the page « État du serveur », in the order of the summary for a same level.</summary>
public enum HealthKey
{
    Conversion,
    Backup,
    Caddy,
    Certificates,
    Disk,
    Memory,
    Processor,
    PcCopy,
    WorkFiles,
    Updates,
}

public enum HealthLevel
{
    /// <summary>Not measured: neither good nor bad.</summary>
    Unknown,
    Good,
    Watch,
    Problem,
}

public sealed record DatabaseReading(string Version, double Milliseconds, long Bytes);

/// <summary>Everything one check read; <paramref name="Clients"/>: the names of those with a conversion.</summary>
public sealed record HealthSnapshot(
    DateTimeOffset At, ServerReading Server, DatabaseReading Database, ConversionOverview Conversions, IReadOnlyDictionary<Guid, string> Clients,
    DateOnly? CopiedOn, int? DaysToFull);

/// <summary>Why the backup's light is not green.</summary>
public enum BackupFinding
{
    Good,
    Unknown,

    /// <summary>Neither the task nor a report: never installed.</summary>
    NotInstalled,

    /// <summary>The task runs, but its script is the old one, that tells nothing.</summary>
    Silent,

    /// <summary>The nightly task is off.</summary>
    Off,

    /// <summary>The last try failed and the last success is too old.</summary>
    Failed,

    /// <summary>No success for <see cref="HealthRules.BackupLateAfter"/>.</summary>
    Late,
}

/// <summary>The thresholds and the light of each line (administration.md, rule 29).</summary>
internal static class HealthRules
{
    public const int DiskWatch = 80;
    public const int DiskProblem = 90;
    public const int MemoryWatch = 90;

    /// <summary>Twice what the processors can do, over 15 minutes: a long conversion alone stays below.</summary>
    public const int ProcessorWatch = 200;

    public static readonly TimeSpan BackupLateAfter = TimeSpan.FromHours(26);
    public static readonly TimeSpan CertificateWatch = TimeSpan.FromDays(14);
    public static readonly TimeSpan CertificateProblem = TimeSpan.FromDays(5);
    public const int CopyWatchDays = 8;

    public static HealthLevel Level(HealthKey key, HealthSnapshot now) => key switch
    {
        HealthKey.Conversion => now.Conversions.Videos.Any(v => v.State == ConversionState.Stuck) ? HealthLevel.Problem : HealthLevel.Good,
        HealthKey.Backup => Backup(now) switch
        {
            BackupFinding.Good => HealthLevel.Good,
            BackupFinding.Unknown => HealthLevel.Unknown,
            BackupFinding.Silent => HealthLevel.Watch,
            _ => HealthLevel.Problem,
        },
        HealthKey.Caddy => now.Server.Caddy switch
        {
            UnitState.Running => HealthLevel.Good,
            UnitState.Stopped => HealthLevel.Problem,
            _ => HealthLevel.Unknown,
        },
        HealthKey.Certificates => Certificates(now),
        HealthKey.Disk => now.Server.Disk is { } disk ? Above(disk.Percent, DiskWatch, DiskProblem) : HealthLevel.Unknown,
        HealthKey.Memory => now.Server.Memory is { } memory ? Above(memory.Percent, MemoryWatch, int.MaxValue) : HealthLevel.Unknown,
        HealthKey.Processor => now.Server.Processor is { } processor ? Above(processor, ProcessorWatch, int.MaxValue) : HealthLevel.Unknown,
        HealthKey.PcCopy => now.CopiedOn is { } day && DaysSince(day, now.At) <= CopyWatchDays ? HealthLevel.Good : HealthLevel.Watch,
        HealthKey.WorkFiles => now.Conversions.ForgottenFiles > 0 ? HealthLevel.Watch : HealthLevel.Good,
        HealthKey.Updates => now.Server.Updates is { } updates
            ? updates.Security > 0 || updates.Restart ? HealthLevel.Watch : HealthLevel.Good
            : HealthLevel.Unknown,
        _ => throw new ArgumentOutOfRangeException(nameof(key)),
    };

    public static BackupFinding Backup(HealthSnapshot now)
    {
        var (timer, report) = (now.Server.BackupTimer, now.Server.Backup);
        if (timer == UnitState.Stopped)
        {
            return BackupFinding.Off;
        }

        if (report.Success is null && report.Try is null)
        {
            return timer switch
            {
                UnitState.Missing => BackupFinding.NotInstalled,
                UnitState.Running => BackupFinding.Silent,
                _ => BackupFinding.Unknown,
            };
        }

        return report.Success is { } success && now.At - success.At <= BackupLateAfter ? BackupFinding.Good
            : report.Try is { Succeeded: false } ? BackupFinding.Failed
            : BackupFinding.Late;
    }

    /// <summary>What is not green, the worst first.</summary>
    public static IReadOnlyList<(HealthKey Key, HealthLevel Level)> Points(HealthSnapshot now) =>
        [.. Enum.GetValues<HealthKey>().Select(k => (Key: k, Level: Level(k, now))).Where(p => p.Level >= HealthLevel.Watch).OrderByDescending(p => p.Level)];

    public static int DaysSince(DateOnly day, DateTimeOffset now) => DateOnly.FromDateTime(now.LocalDateTime).DayNumber - day.DayNumber;

    /// <summary>
    /// In how many days the disk is full if it goes on as between the first and the last <paramref name="days"/>; null without a week of
    /// measures, or when the disk does not fill up.
    /// </summary>
    public static int? DaysToFull(IReadOnlyList<(DateOnly Day, long Used)> days, long free)
    {
        if (days.Count < 2)
        {
            return null;
        }

        var (first, last) = (days.MinBy(d => d.Day), days.MaxBy(d => d.Day));
        var length = last.Day.DayNumber - first.Day.DayNumber;
        var grown = last.Used - first.Used;
        return length < 7 || grown <= 0 ? null : (int)Math.Min(int.MaxValue, free / ((double)grown / length));
    }

    /// <summary>One address without a certificate while another has one is down; without any, nothing could be read.</summary>
    private static HealthLevel Certificates(HealthSnapshot now)
    {
        var all = now.Server.Certificates;
        return all.All(c => c.EndsAt is null) ? HealthLevel.Unknown
            : all.Any(c => c.EndsAt is null) ? HealthLevel.Problem
            : Below(all.Min(c => c.EndsAt!.Value) - now.At, CertificateWatch, CertificateProblem);
    }

    private static HealthLevel Above(int value, int watch, int problem) =>
        value >= problem ? HealthLevel.Problem : value >= watch ? HealthLevel.Watch : HealthLevel.Good;

    private static HealthLevel Below(TimeSpan left, TimeSpan watch, TimeSpan problem) =>
        left < problem ? HealthLevel.Problem : left < watch ? HealthLevel.Watch : HealthLevel.Good;
}
