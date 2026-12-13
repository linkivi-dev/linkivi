using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Linkivi.Integrations.Contracts;
using Microsoft.AspNetCore.WebUtilities;

namespace Linkivi.Integrations.SignIn;

/// <summary>
/// The providers without network (« Integrations:Source » = « Fake »), for the tests, the demo and local work: the authorization page is
/// the local page « Se connecter en tant que … » (<see cref="FakeSignInPage"/>). Like a real provider, it gives the identity only to the
/// verifier whose challenge it received, and puts the nonce it was given in the identity.
/// </summary>
internal sealed class FakeIdentityExchange : IIdentityExchange
{
    private const string Prefix = "fake-identity.";

    /// <summary>Sign-ins started and never finished are forgotten past this count: the demo runs for days.</summary>
    private const int MaxStarted = 1000;

    private readonly ConcurrentDictionary<string, (string Challenge, string Nonce)> started = new();

    /// <summary>The code the fake page sends back for this state and this person.</summary>
    public static string CodeFor(string state, FakePerson person) =>
        Prefix + Base64UrlTextEncoder.Encode(JsonSerializer.SerializeToUtf8Bytes(person with { State = state }));

    /// <summary>The stable id of a fake person: from the address, unless given.</summary>
    public static string SubjectOf(FakePerson person) =>
        person.Subject is { Length: > 0 } subject ? subject : "fake-" + person.Email.Trim().ToLowerInvariant();

    public string AuthorizeAddress(ShippedProvider provider, SignInRecipe recipe, ProviderCredentials credentials, SignInStart start)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(start);
        if (started.Count >= MaxStarted)
        {
            started.Clear();
        }

        started[start.State] = (start.Challenge, start.Nonce);
        return $"{FakeSignInPage.Path(provider.Key)}?state={Uri.EscapeDataString(start.State)}";
    }

    public Task<ProviderIdentity?> ExchangeAsync(
        ShippedProvider provider, SignInRecipe recipe, ProviderCredentials credentials, SignInAnswer answer, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(answer);
        if (Read(answer.Code) is not { State: { } state } person || !started.TryRemove(state, out var start)
            || start.Challenge != Challenge(answer.Verifier) || start.Nonce != answer.Nonce || string.IsNullOrWhiteSpace(person.Email))
        {
            return Task.FromResult<ProviderIdentity?>(null);
        }

        return Task.FromResult<ProviderIdentity?>(new ProviderIdentity(provider.Key, SubjectOf(person), person.Email.Trim(), person.Verified,
            string.IsNullOrWhiteSpace(person.Name) ? null : person.Name.Trim()));
    }

    private static string Challenge(string verifier) => Base64UrlTextEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));

    private static FakePerson? Read(string code)
    {
        if (!code.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<FakePerson>(Base64UrlTextEncoder.Decode(code[Prefix.Length..]));
        }
        catch (Exception e) when (e is JsonException or FormatException)
        {
            return null;
        }
    }
}

/// <summary>Who signs in on the fake page; <see cref="Subject"/> is left empty to take the id from the address.</summary>
internal sealed record FakePerson(string Email, string? Name, bool Verified, string? Subject = null, string? State = null);
