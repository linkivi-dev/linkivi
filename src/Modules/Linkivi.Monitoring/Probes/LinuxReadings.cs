using System.Globalization;

namespace Linkivi.Monitoring.Probes;

/// <summary>Reads what Linux and Debian's tools write, without running anything.</summary>
internal static class LinuxReadings
{
    /// <summary>/proc/meminfo: the memory taken is what is no longer available, the disk cache left out.</summary>
    public static MemoryReading? Memory(string text)
    {
        var (total, available) = (Kilobytes(text, "MemTotal:"), Kilobytes(text, "MemAvailable:"));
        return total is { } all && available is { } left ? new MemoryReading((all - left) * 1024, all * 1024) : null;
    }

    /// <summary>/proc/loadavg: the third number, the average of 15 minutes, for <paramref name="processors"/> processors.</summary>
    public static int? Processor(string text, int processors) =>
        text.Split(' ') is { Length: >= 3 } parts && double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var load)
            ? (int)Math.Round(100 * load / Math.Max(1, processors))
            : null;

    /// <summary>/proc/uptime: its first number, in seconds.</summary>
    public static TimeSpan? Uptime(string text) =>
        double.TryParse(text.Split(' ')[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) ? TimeSpan.FromSeconds(seconds) : null;

    /// <summary>/etc/os-release: « Debian GNU/Linux 13 (trixie) ».</summary>
    public static string? System(string text) =>
        text.Split('\n').FirstOrDefault(l => l.StartsWith("PRETTY_NAME=", StringComparison.Ordinal))?["PRETTY_NAME=".Length..].Trim().Trim('"');

    /// <summary>« systemctl show --property=LoadState,ActiveState ».</summary>
    public static UnitState Unit(string text) =>
        !text.Contains("ActiveState=", StringComparison.Ordinal) ? UnitState.Unknown
        : text.Contains("LoadState=not-found", StringComparison.Ordinal) ? UnitState.Missing
        : text.Contains("ActiveState=active", StringComparison.Ordinal) || text.Contains("ActiveState=reloading", StringComparison.Ordinal) ? UnitState.Running
        : UnitState.Stopped;

    /// <summary>« apt-get --simulate upgrade »: one line « Inst … » for each package, with where it comes from.</summary>
    public static (int Pending, int Security) Updates(string text)
    {
        var lines = text.Split('\n').Where(l => l.StartsWith("Inst ", StringComparison.Ordinal)).ToList();
        return (lines.Count, lines.Count(l => l.Contains("security", StringComparison.OrdinalIgnoreCase)));
    }

    private static long? Kilobytes(string text, string name)
    {
        var line = text.Split('\n').FirstOrDefault(l => l.StartsWith(name, StringComparison.Ordinal));
        return line is not null && long.TryParse(line[name.Length..].Replace("kB", "", StringComparison.Ordinal).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;
    }
}
