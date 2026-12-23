namespace Linkivi.Monitoring;

/// <summary>Settings of the watch, section « Monitoring » of the server's configuration (ADR 0047). None is needed on the server.</summary>
internal sealed class MonitoringOptions
{
    public const string Section = "Monitoring";

    /// <summary>« Server » reads the machine; « Fake » gives the readings a test chooses.</summary>
    public string Source { get; set; } = "Server";

    /// <summary>The folder where the nightly backup says how it went; it holds no data of the clients.</summary>
    public string BackupReportFolder { get; set; } = "/var/lib/linkivi-sauvegarde";

    /// <summary>The disk that is measured; the application's when this folder does not exist.</summary>
    public string DiskPath { get; set; } = "/var/lib/linkivi";

    /// <summary>The addresses whose certificate is read, separated by commas; by default those of <c>Platform:PublicUrl</c>.</summary>
    public string? CertificateHosts { get; set; }

    /// <summary>Where the server takes the requests of the page (scripts/linkivi-commande.sh, ADR 0050).</summary>
    public string CommandSocket { get; set; } = "/run/linkivi-commande.sock";

    /// <summary>The folder where the server tells how the last request goes.</summary>
    public string CommandFolder { get; set; } = "/var/lib/linkivi-commande";

    /// <summary>The public repository on GitHub the versions come from.</summary>
    public string Repository { get; set; } = "linkivi-dev/linkivi";

    /// <summary>Whether the watch runs by itself every minute; the tests run it by hand.</summary>
    public bool Watch { get; set; } = true;
}
