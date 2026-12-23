using System.Diagnostics;
using Microsoft.Extensions.Options;

namespace Linkivi.Monitoring.Probes;

/// <summary>
/// The real server: files of /proc, « systemctl show », « apt-get --simulate », all open to an account without rights. On another system
/// (a developer's Windows) only the disk is measured. Updates are read every six hours, certificates once a day.
/// </summary>
internal sealed class LinuxServerProbe(IOptions<MonitoringOptions> options, CertificateReader certificates, TimeProvider clock) : IServerProbe
{
    private static readonly TimeSpan UpdatesLife = TimeSpan.FromHours(6);
    private static readonly TimeSpan CertificatesLife = TimeSpan.FromDays(1);
    private static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(10);

    private (UpdatesReading? Value, DateTimeOffset Until) updates;
    private (IReadOnlyList<CertificateReading> Value, DateTimeOffset Until) ends = ([], default);

    public async Task<ServerReading> ReadAsync(bool fresh, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        if (fresh || now >= ends.Until)
        {
            var read = await certificates.ReadAsync(cancellationToken).ConfigureAwait(false);
            ends = (read, now + (read.Count > 0 && read.All(c => c.EndsAt is not null) ? CertificatesLife : RetryAfter));
        }

        var reading = new ServerReading
        {
            Disk = Disk(),
            Certificates = ends.Value,
            Backup = BackupReport.Read(options.Value.BackupReportFolder),
        };
        if (!OperatingSystem.IsLinux())
        {
            return reading;
        }

        if (fresh || now >= updates.Until)
        {
            var read = await UpdatesAsync(cancellationToken).ConfigureAwait(false);
            updates = (read, now + (read is null ? RetryAfter : UpdatesLife));
        }

        return reading with
        {
            System = LinuxReadings.System(Text("/etc/os-release")),
            Uptime = LinuxReadings.Uptime(Text("/proc/uptime")),
            Memory = LinuxReadings.Memory(Text("/proc/meminfo")),
            Processor = LinuxReadings.Processor(Text("/proc/loadavg"), Environment.ProcessorCount),
            Updates = updates.Value is { } waiting ? waiting with { Restart = MustRestart() } : null,
            Caddy = await UnitAsync("caddy.service", cancellationToken).ConfigureAwait(false),
            BackupTimer = await UnitAsync("linkivi-sauvegarde.timer", cancellationToken).ConfigureAwait(false),
        };
    }

    private DiskReading? Disk()
    {
        try
        {
            var drive = new DriveInfo(Directory.Exists(options.Value.DiskPath) ? options.Value.DiskPath : AppContext.BaseDirectory);
            return new DiskReading(drive.TotalSize - drive.TotalFreeSpace, drive.AvailableFreeSpace);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    private static async Task<UpdatesReading?> UpdatesAsync(CancellationToken cancellationToken)
    {
        // Without the lock, an ordinary account may ask; nothing is installed.
        var text = await RunAsync("apt-get", ["--simulate", "-o", "Debug::NoLocking=true", "--with-new-pkgs", "upgrade"], cancellationToken).ConfigureAwait(false);
        if (text is null)
        {
            return null;
        }

        var (pending, security) = LinuxReadings.Updates(text);
        return new UpdatesReading(pending, security, false);
    }

    /// <summary>Debian says so in a file, or a kernel newer than the running one is installed.</summary>
    private static bool MustRestart()
    {
        if (File.Exists("/run/reboot-required"))
        {
            return true;
        }

        try
        {
            var newest = new DirectoryInfo("/boot").GetFiles("vmlinuz-*").MaxBy(f => f.LastWriteTimeUtc);
            var running = Text("/proc/sys/kernel/osrelease").Trim();
            return newest is not null && running.Length > 0 && newest.Name != "vmlinuz-" + running && File.Exists("/boot/vmlinuz-" + running);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static async Task<UnitState> UnitAsync(string unit, CancellationToken cancellationToken) =>
        LinuxReadings.Unit(await RunAsync("systemctl", ["show", unit, "--property=LoadState,ActiveState"], cancellationToken).ConfigureAwait(false) ?? "");

    private static string Text(string path)
    {
        try
        {
            return File.ReadAllText(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return "";
        }
    }

    /// <summary>What the program wrote; null when it is missing, fails or takes more than 30 seconds.</summary>
    private static async Task<string?> RunAsync(string program, string[] arguments, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(program, arguments) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        start.Environment["LC_ALL"] = "C";
        using var process = new Process { StartInfo = start };
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(TimeSpan.FromSeconds(30));
        try
        {
            process.Start();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }

        try
        {
            var errors = process.StandardError.ReadToEndAsync(limit.Token);
            var output = await process.StandardOutput.ReadToEndAsync(limit.Token).ConfigureAwait(false);
            await errors.ConfigureAwait(false);
            await process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
            return process.ExitCode == 0 ? output : null;
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            cancellationToken.ThrowIfCancellationRequested();
            return null;
        }
    }
}
