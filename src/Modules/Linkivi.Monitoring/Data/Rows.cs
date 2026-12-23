using Linkivi.Monitoring.Health;

namespace Linkivi.Monitoring.Data;

/// <summary>What the team chose on the page « État du serveur »: a single row.</summary>
internal sealed class WatchSettings
{
    public const int SingleId = 1;

    public const int RecipientsMaxLength = 1000;

    public int Id { get; set; } = SingleId;

    /// <summary>The addresses of the alerts, separated by commas; null for the super-administrator's.</summary>
    public string? Recipients { get; set; }

    /// <summary>The <see cref="Alerts.AlertKind"/> turned off, separated by commas: a new kind is on.</summary>
    public string Muted { get; set; } = "";

    /// <summary>The last copy of the backups on a computer, noted by hand.</summary>
    public DateOnly? CopiedOn { get; set; }
}

/// <summary>A problem seen by the watch, from its start to its end.</summary>
internal sealed class ProblemRow
{
    public Guid Id { get; set; }

    public HealthKey Key { get; set; }

    public HealthLevel Level { get; set; }

    public DateTimeOffset StartedAt { get; set; }

    /// <summary>The last check that saw it.</summary>
    public DateTimeOffset SeenAt { get; set; }

    public DateTimeOffset? MailedAt { get; set; }

    public HealthLevel? MailedLevel { get; set; }

    public DateTimeOffset? ResolvedAt { get; set; }
}

/// <summary>An error of the server's log on a day, with none of the values it carried (administration.md, rule 35).</summary>
internal sealed class ErrorDay
{
    public string Key { get; set; } = "";

    public DateOnly Day { get; set; }

    public string Source { get; set; } = "";

    public string Message { get; set; } = "";

    public string Detail { get; set; } = "";

    public string Version { get; set; } = "";

    public int Count { get; set; }

    public DateTimeOffset LastAt { get; set; }
}

/// <summary>The disk used on a day, to tell when it will be full (administration.md, rule 29).</summary>
internal sealed class DiskDay
{
    public DateOnly Day { get; set; }

    public long UsedBytes { get; set; }
}
