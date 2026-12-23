using Linkivi.Media.Contracts;
using Linkivi.Monitoring;
using Linkivi.Monitoring.Alerts;
using Linkivi.Monitoring.Data;
using Linkivi.Monitoring.Health;
using Linkivi.Monitoring.Probes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Linkivi.Integration.Tests.Monitoring;

/// <summary>The lights and their thresholds (administration.md, rule 29), and what Linux writes (rule 28).</summary>
public class HealthRuleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 23, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(79, HealthLevel.Good)]
    [InlineData(80, HealthLevel.Watch)]
    [InlineData(89, HealthLevel.Watch)]
    [InlineData(90, HealthLevel.Problem)]
    public void The_disk_is_orange_at_80_percent_and_red_at_90(int used, HealthLevel expected) =>
        Assert.Equal(expected, HealthRules.Level(HealthKey.Disk, Snapshot(new ServerReading { Disk = new DiskReading(used, 100 - used) })));

    [Theory]
    [InlineData(15, HealthLevel.Good)]
    [InlineData(13, HealthLevel.Watch)]
    [InlineData(4, HealthLevel.Problem)]
    [InlineData(-1, HealthLevel.Problem)]
    public void The_first_certificate_to_end_gives_the_light(int days, HealthLevel expected) =>
        Assert.Equal(expected, HealthRules.Level(HealthKey.Certificates, Snapshot(new ServerReading
        {
            Certificates = [new("app.linkivi.test", Now.AddDays(80)), new("admin.linkivi.test", Now.AddDays(days))],
        })));

    [Fact]
    public void An_address_that_lost_its_certificate_is_red_but_nothing_read_at_all_is_not_measured()
    {
        HealthLevel Of(params CertificateReading[] read) => HealthRules.Level(HealthKey.Certificates, Snapshot(new ServerReading { Certificates = read }));

        Assert.Equal(HealthLevel.Problem, Of(new("app.linkivi.test", null), new("admin.linkivi.test", Now.AddDays(80))));
        Assert.Equal(HealthLevel.Unknown, Of(new CertificateReading("app.linkivi.test", null)));
        Assert.Equal(HealthLevel.Unknown, Of());
    }

    [Theory]
    [InlineData("Running", 25, true, "Good")]
    [InlineData("Running", 25, false, "Good")]
    [InlineData("Running", 27, true, "Late")]
    [InlineData("Running", 27, false, "Failed")]
    [InlineData("Running", null, false, "Failed")]
    [InlineData("Running", null, null, "Silent")]
    [InlineData("Missing", null, null, "NotInstalled")]
    [InlineData("Stopped", 2, true, "Off")]
    [InlineData("Unknown", null, null, "Unknown")]
    public void The_backup_is_red_after_26_hours_without_success(string timer, int? hours, bool? tried, string expected)
    {
        var reading = new BackupReading(
            hours is { } h ? new BackupSuccess(Now.AddHours(-h), 10, 14, 100) : null,
            tried is { } ok ? new BackupTry(Now.AddHours(-1), ok) : null);

        Assert.Equal(Enum.Parse<BackupFinding>(expected), HealthRules.Backup(Snapshot(new ServerReading { BackupTimer = Enum.Parse<UnitState>(timer), Backup = reading })));
    }

    [Fact]
    public void What_is_not_measured_is_neither_good_nor_bad()
    {
        var points = HealthRules.Points(Snapshot(new ServerReading()) with { CopiedOn = new DateOnly(2026, 12, 20) });

        Assert.Empty(points);
    }

    [Fact]
    public void The_copy_on_a_computer_is_orange_after_8_days_or_when_none_is_noted()
    {
        HealthLevel Of(DateOnly? day) => HealthRules.Level(HealthKey.PcCopy, Snapshot(new ServerReading()) with { CopiedOn = day });
        var today = DateOnly.FromDateTime(Now.LocalDateTime);

        Assert.Equal([HealthLevel.Watch, HealthLevel.Good, HealthLevel.Watch], [Of(null), Of(today.AddDays(-8)), Of(today.AddDays(-9))]);
    }

    [Fact]
    public void The_disk_forecast_needs_a_week_of_measures_that_go_up()
    {
        var day = new DateOnly(2026, 12, 1);

        Assert.Equal(50, HealthRules.DaysToFull([(day, 100), (day.AddDays(3), 500), (day.AddDays(10), 200)], 500));
        Assert.Null(HealthRules.DaysToFull([(day, 100), (day.AddDays(6), 200)], 500));
        Assert.Null(HealthRules.DaysToFull([(day, 200), (day.AddDays(10), 100)], 500));
        Assert.Null(HealthRules.DaysToFull([(day, 200)], 500));
    }

    [Fact]
    public void A_problem_is_told_once_again_when_it_gets_worse_and_each_day_it_stays_red()
    {
        ProblemRow Row(HealthLevel level, HealthLevel? mailed, double hours) => new() { Level = level, MailedLevel = mailed, MailedAt = mailed is null ? null : Now.AddHours(-hours) };

        Assert.Equal(AlertStep.Tell, AlertRules.Next(Row(HealthLevel.Watch, null, 0), Now));
        Assert.Equal(AlertStep.None, AlertRules.Next(Row(HealthLevel.Watch, HealthLevel.Watch, 48), Now));
        Assert.Equal(AlertStep.Tell, AlertRules.Next(Row(HealthLevel.Problem, HealthLevel.Watch, 1), Now));
        Assert.Equal(AlertStep.None, AlertRules.Next(Row(HealthLevel.Problem, HealthLevel.Problem, 23), Now));
        Assert.Equal(AlertStep.TellAgain, AlertRules.Next(Row(HealthLevel.Problem, HealthLevel.Problem, 24), Now));
    }

    [Theory]
    [InlineData("a@horizon.test, b@horizon.test", 2)]
    [InlineData("a@horizon.test; A@horizon.test", 1)]
    [InlineData("a@horizon.test, équipe", null)]
    [InlineData(" ", null)]
    public void The_addresses_are_all_read_or_refused(string text, int? expected) => Assert.Equal(expected, AlertRules.Addresses(text)?.Count);

    [Fact]
    public void Linux_and_Debian_are_read()
    {
        Assert.Equal(new MemoryReading(6 * 1024, 8 * 1024), LinuxReadings.Memory("MemTotal:       8 kB\nMemFree:        1 kB\nMemAvailable:   2 kB\n"));
        Assert.Equal(46, LinuxReadings.Processor("0.10 0.50 0.92 1/200 4242\n", 2));
        Assert.Equal(TimeSpan.FromDays(1), LinuxReadings.Uptime("86400.00 1234.5\n"));
        Assert.Equal("Debian GNU/Linux 13 (trixie)", LinuxReadings.System("NAME=\"Debian\"\nPRETTY_NAME=\"Debian GNU/Linux 13 (trixie)\"\n"));
        Assert.Equal((2, 1), LinuxReadings.Updates(
            "Reading package lists...\nInst curl [8.14.1-2] (8.14.1-2+deb13u1 Debian-Security:13/stable-security [amd64])\nInst tzdata [2026a] (2026b Debian:13.6/stable [all])\nConf curl\n"));
    }

    [Theory]
    [InlineData("LoadState=loaded\nActiveState=active\n", UnitState.Running)]
    [InlineData("LoadState=loaded\nActiveState=inactive\n", UnitState.Stopped)]
    [InlineData("LoadState=loaded\nActiveState=failed\n", UnitState.Stopped)]
    [InlineData("LoadState=not-found\nActiveState=inactive\n", UnitState.Missing)]
    [InlineData("", UnitState.Unknown)]
    public void The_state_of_a_service_is_read(string text, UnitState expected) => Assert.Equal(expected, LinuxReadings.Unit(text));

    [Fact]
    public void The_report_of_the_backup_is_read_and_a_damaged_one_counts_as_missing()
    {
        var folder = Directory.CreateTempSubdirectory("linkivi-backup-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "reussite.json"), """{"date":"2026-12-22T02:30:09+01:00","octets":88080384,"gardees":14,"octets_dossier":1153433600}""");
            File.WriteAllText(Path.Combine(folder, "essai.json"), """{"date":"2026-12-22T02:30:09+01:00","reussi":true}""");
            var read = BackupReport.Read(folder);
            File.WriteAllText(Path.Combine(folder, "reussite.json"), "{\"date\":");
            var damaged = BackupReport.Read(folder);

            Assert.Equal((88080384L, 14, 1153433600L), (read.Success!.Bytes, read.Success.Kept, read.Success.FolderBytes));
            Assert.True(read.Try!.Succeeded);
            Assert.Null(damaged.Success);
            Assert.Equal(new BackupReading(null, null), BackupReport.Read(Path.Combine(folder, "absent")));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task The_machine_of_the_tests_is_really_read()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "The readings are those of a Linux server.");
        var options = Options.Create(new MonitoringOptions());
        var probe = new LinuxServerProbe(options, new CertificateReader(options, new ConfigurationBuilder().Build()), TimeProvider.System);

        var read = await probe.ReadAsync(fresh: false, TestContext.Current.CancellationToken);

        Assert.NotNull(read.System);
        Assert.NotNull(read.Processor);
        Assert.True(read.Uptime > TimeSpan.Zero);
        Assert.InRange(read.Memory!.Percent, 1, 100);
        Assert.InRange(read.Disk!.Percent, 1, 100);
        Assert.Empty(read.Certificates);
    }

    [Fact]
    public void The_certificates_read_are_those_of_the_public_address()
    {
        Assert.Equal(["app.linkivi.test", "admin.linkivi.test", "player.linkivi.test"], CertificateReader.Hosts(null, "https://app.linkivi.test").Select(h => h.Host));
        Assert.Equal(["ecrans.horizon.test"], CertificateReader.Hosts("", "https://ecrans.horizon.test/").Select(h => h.Host));
        Assert.Equal(["a.test", "b.test"], CertificateReader.Hosts("a.test, b.test", "https://app.linkivi.test").Select(h => h.Host));
        Assert.Empty(CertificateReader.Hosts(null, "http://localhost:5100"));
    }

    private static HealthSnapshot Snapshot(ServerReading server) =>
        new(Now, server, new DatabaseReading("19.0", 1, 100), ApplicationRuleTests.Quiet, new ConversionOverview([], 0, 0, 0, 0), new Dictionary<Guid, string>(), null, null);
}
