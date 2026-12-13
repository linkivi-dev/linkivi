using Linkivi.Integrations.Contracts;

namespace Linkivi.Integrations.Checks;

/// <summary>
/// The providers without network (« Integrations:Source » = « Fake »), for the tests, the demo and local work: every credential is
/// accepted, except a client id or a secret that starts with « refuse ».
/// </summary>
internal sealed class FakeCredentialsCheck : ICredentialsCheck
{
    public const string RefusedPrefix = "refuse";

    public Task<CheckResult> CheckAsync(ShippedProvider provider, ProviderCredentials credentials, string callback, CancellationToken cancellationToken) =>
        Task.FromResult(credentials.ClientId.StartsWith(RefusedPrefix, StringComparison.OrdinalIgnoreCase)
            || credentials.ClientSecret.StartsWith(RefusedPrefix, StringComparison.OrdinalIgnoreCase)
            ? new CheckResult(CheckOutcome.Refused, "invalid_client: client authentication failed (test provider)")
            : new CheckResult(CheckOutcome.Accepted, "invalid_grant (test provider)"));
}
