using System.Collections.Concurrent;
using Linkivi.Integrations.Contracts;

namespace Linkivi.Google;

/// <summary>
/// Google without network (« Google:Source » = « Fake »), for the tests, the demo and local work: its authorization page is
/// <see cref="GoogleEndpoints.FakePath"/>. Like Google, it gives the account only to the verifier whose challenge it received.
/// </summary>
internal sealed class FakeGoogleProvider : IGoogleProvider
{
    private const string Allowed = "fake-google-code.";

    private const string Unticked = "fake-google-unticked.";

    private readonly ConcurrentDictionary<string, string> challenges = new();

    /// <summary>The account « Autoriser » connects; the tests change it.</summary>
    public string Email { get; set; } = "affichage@horizon-sa.example";

    /// <summary>Google refuses every refresh token: the access was withdrawn.</summary>
    public bool Lost { get; set; }

    /// <summary>The tokens Linkivi asked to revoke, for the tests.</summary>
    public ConcurrentQueue<string> Revoked { get; } = new();

    public static string CodeFor(string state) => Allowed + state;

    /// <summary>The code of a person who left the box of the access to the files empty.</summary>
    public static string UntickedCodeFor(string state) => Unticked + state;

    public string AuthorizeAddress(ProviderCredentials credentials, string state, string challenge, string redirect)
    {
        challenges[state] = challenge;
        return $"{GoogleEndpoints.FakePath}?state={Uri.EscapeDataString(state)}";
    }

    public Task<GoogleAnswer> ExchangeAsync(ProviderCredentials credentials, string code, string verifier, string redirect, CancellationToken cancellationToken)
    {
        if (code.StartsWith(Unticked, StringComparison.Ordinal))
        {
            return Task.FromResult(new GoogleAnswer(null, Unticked: true));
        }

        return Task.FromResult(code.StartsWith(Allowed, StringComparison.Ordinal) && challenges.TryRemove(code[Allowed.Length..], out var challenge)
            && challenge == GoogleConnection.Challenge(verifier)
            ? new GoogleAnswer(new GoogleGrant($"fake-refresh-{Guid.NewGuid():N}", $"fake-{Email}", Email))
            : new GoogleAnswer(null));
    }

    public Task<GoogleTokens?> RefreshAsync(ProviderCredentials credentials, string refreshToken, CancellationToken cancellationToken) =>
        Task.FromResult(!Lost && refreshToken.StartsWith("fake-refresh-", StringComparison.Ordinal)
            ? new GoogleTokens($"fake-access-{Guid.NewGuid():N}", null, TimeSpan.FromHours(1))
            : null);

    public Task RevokeAsync(string refreshToken, CancellationToken cancellationToken)
    {
        Revoked.Enqueue(refreshToken);
        return Task.CompletedTask;
    }
}
