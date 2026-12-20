namespace Linkivi.Immich;

/// <summary>
/// The fake Immich of the tests and the demo (ADR 0039), without network: a host with « down » does not answer, with « old » is Immich 2.4; a key
/// that starts with « refuse » is refused, with « partial » lacks « asset.view » and « asset.download »; otherwise « Affichage Horizon »,
/// Immich 4.0.0, 6 albums.
/// </summary>
internal sealed class FakeImmichServer : IImmichServer
{
    public Task<Probe> ProbeAsync(Uri address, string key, CancellationToken cancellationToken) =>
        Task.FromResult<Probe>(
            address.Host.Contains("down", StringComparison.OrdinalIgnoreCase) ? new Probe.Unreachable()
            : address.Host.Contains("old", StringComparison.OrdinalIgnoreCase) ? new Probe.TooOld("2.4.1")
            : key.StartsWith("refuse", StringComparison.Ordinal) ? new Probe.KeyRefused()
            : key.StartsWith("partial", StringComparison.Ordinal) ? new Probe.Reached("4.0.0", ["album.read", "asset.read", "user.read"], "Affichage Horizon", 6)
            : new Probe.Reached("4.0.0", ["all"], "Affichage Horizon", 6));
}
