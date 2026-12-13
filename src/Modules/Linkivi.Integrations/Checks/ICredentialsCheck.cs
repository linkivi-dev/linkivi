using Linkivi.Integrations.Contracts;

namespace Linkivi.Integrations.Checks;

/// <summary>
/// « Tester » (rule 11; ADR 0035): asks the provider whether it accepts the credentials, with nobody signed in, by sending a code that
/// does not exist to its token address. Real providers, or the fake one of the tests and the demo (« Integrations:Source »).
/// </summary>
internal interface ICredentialsCheck
{
    Task<CheckResult> CheckAsync(ShippedProvider provider, ProviderCredentials credentials, string callback, CancellationToken cancellationToken);
}

internal enum CheckOutcome
{
    /// <summary>The provider recognized the credentials and only refused the made-up code.</summary>
    Accepted,

    /// <summary>The provider refused the client id or the secret.</summary>
    Refused,

    /// <summary>No usable answer: network, time-out, unknown answer.</summary>
    Unreachable,
}

/// <summary>The outcome, with the provider's own words (shown as is: the console is the Linkivi team's).</summary>
internal sealed record CheckResult(CheckOutcome Outcome, string? Message);
