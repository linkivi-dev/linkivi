using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Linkivi.Integrations.Contracts;
using Linkivi.Notifications.Contracts;
using Linkivi.Screens.Contracts;

namespace Linkivi.Monitoring.Application;

/// <summary>
/// What the clients use (administration.md, rule 34). <paramref name="Payments"/> is null while Stripe is not plugged;
/// <paramref name="Settling"/>: Linkivi has just started, its screens are coming back.
/// </summary>
public sealed record ApplicationReading(
    ScreenPulse Screens, EmailPulse Emails, PaymentNotices? Payments, bool StorePlugged, IReadOnlyDictionary<OutsideService, ServiceCalls> Calls,
    bool Settling = false);

public enum OutsideService
{
    ObjectStorage,
    Canva,
    Google,
    Weather,
}

/// <summary>
/// The calls since Linkivi started: the last one that worked, and how many failed one after the other since, from
/// <paramref name="FailingSince"/> on.
/// </summary>
public sealed record ServiceCalls(DateTimeOffset? WorkedAt, int Failures, DateTimeOffset? FailingSince);

/// <summary>
/// Follows the real calls to the outside services through .NET's own measures, without any call of its own (ADR 0047). A refusal such as
/// « not found » is an answer: only a call without answer, a fault of the service (5xx) and « too many calls » (429) count as failures.
/// </summary>
internal sealed class CallWatch : IDisposable
{
    /// <summary>A call given up sooner was given up by Linkivi, a page closed for instance: it says nothing of the service.</summary>
    private const double PatientSeconds = 10;

    private readonly ConcurrentDictionary<OutsideService, ServiceCalls> calls = new();
    private readonly MeterListener listener = new();
    private readonly TimeProvider clock;
    private volatile string? storeHost;

    public CallWatch(TimeProvider clock)
    {
        this.clock = clock;
        listener.InstrumentPublished = (instrument, self) =>
        {
            if (instrument is { Name: "http.client.request.duration", Meter.Name: "System.Net.Http" })
            {
                self.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<double>((_, seconds, tags, _) => Measured(seconds, tags));
        listener.Start();
    }

    public IReadOnlyDictionary<OutsideService, ServiceCalls> Calls => calls.ToDictionary();

    /// <summary>The address of the object store plugged; null when the media are on the server.</summary>
    public void WatchStore(string? address)
    {
        var host = Uri.TryCreate(address, UriKind.Absolute, out var read) ? read.Host : null;
        if (host != storeHost)
        {
            storeHost = host;
            calls.TryRemove(OutsideService.ObjectStorage, out _);
        }
    }

    public void Dispose() => listener.Dispose();

    internal void Note(string? host, string? error, double seconds = 0)
    {
        var givenUp = error is not null && error.EndsWith("CanceledException", StringComparison.Ordinal) && seconds < PatientSeconds;
        if (givenUp || ServiceOf(host) is not { } service)
        {
            return;
        }

        var failed = error is not null && (!int.TryParse(error, out var status) || status is 429 or >= 500);
        var now = clock.GetUtcNow();
        calls.AddOrUpdate(
            service,
            _ => failed ? new ServiceCalls(null, 1, now) : new ServiceCalls(now, 0, null),
            (_, known) => failed ? known with { Failures = known.Failures + 1, FailingSince = known.FailingSince ?? now } : new ServiceCalls(now, 0, null));
    }

    private void Measured(double seconds, ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        string? host = null, error = null;
        foreach (var tag in tags)
        {
            if (tag.Key == "server.address")
            {
                host = tag.Value as string;
            }
            else if (tag.Key == "error.type")
            {
                error = tag.Value as string;
            }
        }

        Note(host, error, seconds);
    }

    private OutsideService? ServiceOf(string? host) => host switch
    {
        null => null,
        _ when storeHost is { } store && (host == store || host.EndsWith("." + store, StringComparison.OrdinalIgnoreCase)) => OutsideService.ObjectStorage,
        _ when Within(host, "canva.com") => OutsideService.Canva,
        _ when Within(host, "googleapis.com") || Within(host, "googleusercontent.com") => OutsideService.Google,
        _ when Within(host, "met.no") => OutsideService.Weather,
        _ => null,
    };

    private static bool Within(string host, string domain) =>
        host.Equals(domain, StringComparison.OrdinalIgnoreCase) || host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase);
}
