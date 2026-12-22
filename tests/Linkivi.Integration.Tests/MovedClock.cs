namespace Linkivi.Integration.Tests;

/// <summary>The real clock, moved forward by a test; the timers keep their real pace.</summary>
internal sealed class MovedClock : TimeProvider
{
    public TimeSpan Offset { get; set; }

    public override DateTimeOffset GetUtcNow() => System.GetUtcNow() + Offset;
}
