namespace Linkivi.Monitoring.Probes;

public enum UnitState
{
    /// <summary>Could not be read, or not a Linux server.</summary>
    Unknown,
    Missing,
    Stopped,
    Running,
}

/// <summary>Bytes; <paramref name="Free"/> is what Linkivi may still write.</summary>
public sealed record DiskReading(long Used, long Free)
{
    public long Total => Used + Free;

    public int Percent => Total == 0 ? 0 : (int)Math.Ceiling(100d * Used / Total);
}

public sealed record MemoryReading(long Used, long Total)
{
    public int Percent => Total == 0 ? 0 : (int)Math.Round(100d * Used / Total);
}

/// <summary>Packages waiting for an update, of which security ones; <paramref name="Restart"/>: the server must restart to finish one.</summary>
public sealed record UpdatesReading(int Pending, int Security, bool Restart);

/// <summary>What the nightly backup wrote: its last success, and its last try.</summary>
public sealed record BackupReading(BackupSuccess? Success, BackupTry? Try);

public sealed record BackupSuccess(DateTimeOffset At, long Bytes, int Kept, long FolderBytes);

public sealed record BackupTry(DateTimeOffset At, bool Succeeded);

/// <summary><paramref name="EndsAt"/> is null when the address presented no certificate for its name.</summary>
public sealed record CertificateReading(string Host, DateTimeOffset? EndsAt);

/// <summary>The machine Linkivi runs on; what could not be read is null, or <see cref="UnitState.Unknown"/>.</summary>
public sealed record ServerReading
{
    /// <summary>« Debian GNU/Linux 13 (trixie) ».</summary>
    public string? System { get; init; }

    public TimeSpan? Uptime { get; init; }

    public DiskReading? Disk { get; init; }

    public MemoryReading? Memory { get; init; }

    /// <summary>The average load of the last 15 minutes, in percent of what the processors can do; over 100 when work waits.</summary>
    public int? Processor { get; init; }

    public UpdatesReading? Updates { get; init; }

    public UnitState Caddy { get; init; }

    public UnitState BackupTimer { get; init; }

    public BackupReading Backup { get; init; } = new(null, null);

    public IReadOnlyList<CertificateReading> Certificates { get; init; } = [];
}

/// <summary>Reads the server (administration.md, rule 28; ADR 0047): it only reads, with the rights of the « linkivi » account.</summary>
internal interface IServerProbe
{
    /// <summary><paramref name="fresh"/>: also reads again what is otherwise kept for hours (updates, certificates).</summary>
    Task<ServerReading> ReadAsync(bool fresh, CancellationToken cancellationToken);
}

/// <summary>The readings a test chooses (Monitoring:Source = Fake).</summary>
internal sealed class FakeServerProbe : IServerProbe
{
    private const long Gigabyte = 1L << 30;

    public ServerReading Reading { get; set; } = new()
    {
        System = "Debian GNU/Linux 13 (trixie)",
        Uptime = TimeSpan.FromDays(34),
        Disk = new DiskReading(31 * Gigabyte, 49 * Gigabyte),
        Memory = new MemoryReading(2 * Gigabyte, 8 * Gigabyte),
        Processor = 12,
        Updates = new UpdatesReading(0, 0, false),
        Caddy = UnitState.Running,
        BackupTimer = UnitState.Running,
        Backup = new BackupReading(new BackupSuccess(DateTimeOffset.UtcNow.AddHours(-3), 84L << 20, 14, 1100L << 20), new BackupTry(DateTimeOffset.UtcNow.AddHours(-3), true)),
        Certificates = [new CertificateReading("app.linkivi.test", DateTimeOffset.UtcNow.AddDays(80))],
    };

    public Task<ServerReading> ReadAsync(bool fresh, CancellationToken cancellationToken) => Task.FromResult(Reading);
}
