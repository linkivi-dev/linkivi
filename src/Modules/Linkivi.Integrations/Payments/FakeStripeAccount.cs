namespace Linkivi.Integrations.Payments;

/// <summary>
/// Stripe without network, for the tests, the demo and local work: any secret key is accepted, except one that holds « refuse »; one that
/// holds « other » belongs to another account. Its webhooks sign with « fake », like the fake payment provider of the Organizations module.
/// </summary>
internal sealed class FakeStripeAccount : IStripeAccount
{
    public const string AccountId = "acct_fake";

    public const string OtherAccountId = "acct_other";

    public const string Signing = "fake";

    /// <summary>What <see cref="UndeliveredAsync"/> answers, chosen by a test.</summary>
    public int? Undelivered { get; set; } = 0;

    private readonly HashSet<string> webhooks = [];
    private readonly Lock gate = new();

    public Task<StripeCheck> CheckAsync(string secretKey, CancellationToken cancellationToken) =>
        Task.FromResult(secretKey.Contains("refuse", StringComparison.OrdinalIgnoreCase)
            ? new StripeCheck(StripeOutcome.Refused, Message: "Invalid API Key provided (test Stripe)")
            : secretKey.Contains("other", StringComparison.OrdinalIgnoreCase)
            ? new StripeCheck(StripeOutcome.Accepted, OtherAccountId, "Autre SA")
            : new StripeCheck(StripeOutcome.Accepted, AccountId, "Linkivi"));

    public Task<(string Id, string SigningSecret)> CreateWebhookAsync(string secretKey, string address, CancellationToken cancellationToken)
    {
        var id = "we_" + Guid.NewGuid().ToString("N")[..12];
        lock (gate)
        {
            webhooks.Add(id);
        }

        return Task.FromResult((id, Signing));
    }

    public Task<bool> WebhookExistsAsync(string secretKey, string id, CancellationToken cancellationToken)
    {
        lock (gate)
        {
            return Task.FromResult(webhooks.Contains(id));
        }
    }

    public Task DeleteWebhookAsync(string secretKey, string id, CancellationToken cancellationToken)
    {
        lock (gate)
        {
            webhooks.Remove(id);
        }

        return Task.CompletedTask;
    }

    public Task<string> CreatePortalAsync(string secretKey, CancellationToken cancellationToken) =>
        Task.FromResult("bpc_" + Guid.NewGuid().ToString("N")[..12]);

    public Task<int?> UndeliveredAsync(string secretKey, DateTimeOffset from, DateTimeOffset until, CancellationToken cancellationToken) =>
        Task.FromResult(Undelivered);
}
