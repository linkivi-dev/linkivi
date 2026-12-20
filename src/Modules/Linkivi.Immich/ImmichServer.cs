namespace Linkivi.Immich;

/// <summary>What a server answered to the try of « Tester » and « Connecter » (ADR 0039).</summary>
internal abstract record Probe
{
    /// <summary>No answer, a certificate not valid, or not an Immich server.</summary>
    public sealed record Unreachable : Probe;

    /// <summary>Immich before version 3.</summary>
    public sealed record TooOld(string Version) : Probe;

    /// <summary>Immich refused the key.</summary>
    public sealed record KeyRefused : Probe;

    /// <summary>The key works: its rights (« all » for every one), the Immich account, and its albums.</summary>
    public sealed record Reached(string Version, IReadOnlyList<string> Rights, string UserName, int Albums) : Probe;
}

/// <summary>The Immich servers, real (<see cref="WebImmichServer"/>) or fake (<see cref="FakeImmichServer"/>).</summary>
internal interface IImmichServer
{
    /// <summary>The oldest major version Linkivi reads (rule 105).</summary>
    const int OldestMajor = 3;

    /// <summary>Tries an address already checked by <see cref="ImmichAddress"/>, with a key.</summary>
    Task<Probe> ProbeAsync(Uri address, string key, CancellationToken cancellationToken);
}
