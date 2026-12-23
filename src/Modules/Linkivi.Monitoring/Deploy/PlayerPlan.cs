using Linkivi.Screens.Contracts;

namespace Linkivi.Monitoring.Deploy;

/// <summary>The players offered now beside those that are ready. One put by hand may be newer than what is ready: it stays (rule 36).</summary>
public sealed record PlayerPlan(PlayerDownloads Now, string? Ready)
{
    /// <summary>« 1.0.421 », or each with its name when they differ; empty when nothing is offered.</summary>
    public string Served => Now switch
    {
        { AndroidTv: null, RaspberryPi: null } => "",
        var n when n.AndroidTv == n.RaspberryPi => n.AndroidTv!,
        var n => string.Join(", ", new[] { n.AndroidTv is null ? null : $"Android {n.AndroidTv}", n.RaspberryPi is null ? null : $"Raspberry Pi {n.RaspberryPi}" }.Where(p => p is not null)),
    };

    public bool IsNewer => Replaces(Now.AndroidTv) || Replaces(Now.RaspberryPi);

    public bool IsOlder => IsPassed(Now.AndroidTv) || IsPassed(Now.RaspberryPi);

    /// <summary>What is offered once deployed.</summary>
    public string? After(string? served) => IsPassed(served) ? served : Ready;

    private bool Replaces(string? served) => Ready is not null && (served is null || Compare(served, Ready) < 0);

    private bool IsPassed(string? served) => Ready is not null && served is not null && Compare(served, Ready) > 0;

    private static int Compare(string left, string right) =>
        Version.TryParse(left, out var l) && Version.TryParse(right, out var r) ? l.CompareTo(r) : string.CompareOrdinal(left, right);
}
