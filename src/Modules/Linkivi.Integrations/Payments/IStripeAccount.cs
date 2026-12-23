namespace Linkivi.Integrations.Payments;

/// <summary>
/// What the console asks Stripe with the secret key (administration.md, rule 19; ADR 0038): the account behind the key, then the webhook
/// and the customer portal Linkivi creates there. Stripe itself, or the fake one of the tests and the demo (« Integrations:Source »).
/// </summary>
internal interface IStripeAccount
{
    Task<StripeCheck> CheckAsync(string secretKey, CancellationToken cancellationToken);

    /// <summary>The webhook to <paramref name="address"/> for the notices Linkivi reads, with its signing secret.</summary>
    Task<(string Id, string SigningSecret)> CreateWebhookAsync(string secretKey, string address, CancellationToken cancellationToken);

    Task<bool> WebhookExistsAsync(string secretKey, string id, CancellationToken cancellationToken);

    /// <summary>Best effort: a webhook already gone is no error.</summary>
    Task DeleteWebhookAsync(string secretKey, string id, CancellationToken cancellationToken);

    /// <summary>The customer portal: card, invoices, cancellation at the end of the period, no change of offer.</summary>
    Task<string> CreatePortalAsync(string secretKey, CancellationToken cancellationToken);

    /// <summary>How many notices for Linkivi, made between these times, Stripe could not deliver (100 at most); null when it does not answer.</summary>
    Task<int?> UndeliveredAsync(string secretKey, DateTimeOffset from, DateTimeOffset until, CancellationToken cancellationToken);
}

internal enum StripeOutcome
{
    Accepted,
    Refused,
    Unreachable,
}

/// <summary>Stripe's answer: the account and its mode when it accepts the key, its own words otherwise.</summary>
internal sealed record StripeCheck(StripeOutcome Outcome, string? AccountId = null, string? AccountName = null, string? Message = null);

/// <summary>The shapes of Stripe's keys (decision 1 of the maquette): a secret or restricted key, never the publishable one.</summary>
internal static class StripeKey
{
    public static bool IsPublishable(string key) => key.StartsWith("pk_", StringComparison.Ordinal);

    public static bool IsSecret(string key) => key.StartsWith("sk_", StringComparison.Ordinal) || key.StartsWith("rk_", StringComparison.Ordinal);

    public static bool IsLive(string key) => key.StartsWith("sk_live_", StringComparison.Ordinal) || key.StartsWith("rk_live_", StringComparison.Ordinal);

    /// <summary>« acct_1Q…:test »: what the products and the tax rate created at Stripe belong to.</summary>
    public static string Account(string accountId, bool live) => $"{accountId}:{(live ? "live" : "test")}";
}
