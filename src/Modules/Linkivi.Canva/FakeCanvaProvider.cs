using System.Collections.Concurrent;
using Linkivi.Integrations.Contracts;

namespace Linkivi.Canva;

/// <summary>
/// Canva without network (« Canva:Source » = « Fake »), for the tests, the demo and local work: its authorization page is
/// <see cref="CanvaEndpoints.FakePath"/>, where « Autoriser » gives <see cref="CodeFor"/> and « Refuser » gives « access_denied ». Like
/// Canva, it gives the account only to the verifier whose challenge it received.
/// </summary>
internal sealed class FakeCanvaProvider : ICanvaProvider
{
    public const string DisplayName = "Horizon SA · Communication";

    private const string Prefix = "fake-canva-code.";

    private readonly ConcurrentDictionary<string, string> challenges = new();

    /// <summary>The tokens Linkivi asked to revoke, for the tests.</summary>
    public ConcurrentQueue<string> Revoked { get; } = new();

    /// <summary>The code « Autoriser » sends back for a connection.</summary>
    public static string CodeFor(string state) => Prefix + state;

    public string AuthorizeAddress(ProviderCredentials credentials, string state, string challenge, string redirect)
    {
        challenges[state] = challenge;
        return $"{CanvaEndpoints.FakePath}?state={Uri.EscapeDataString(state)}";
    }

    public Task<CanvaGrant?> ExchangeAsync(ProviderCredentials credentials, string code, string verifier, string redirect, CancellationToken cancellationToken) =>
        Task.FromResult(code.StartsWith(Prefix, StringComparison.Ordinal) && challenges.TryRemove(code[Prefix.Length..], out var challenge)
            && challenge == CanvaConnection.Challenge(verifier)
            ? new CanvaGrant($"fake-refresh-{Guid.NewGuid():N}", "fake-user", "fake-team", DisplayName)
            : null);

    public Task RevokeAsync(ProviderCredentials credentials, string refreshToken, CancellationToken cancellationToken)
    {
        Revoked.Enqueue(refreshToken);
        return Task.CompletedTask;
    }
}
