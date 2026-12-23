namespace Linkivi.Integrations.Contracts;

/// <summary>
/// The notices of Stripe: the last one received (null when the server's configuration gives the keys, which keeps no date), and how many
/// it could not deliver to Linkivi these last days (null when Stripe did not answer).
/// </summary>
public sealed record PaymentNotices(DateTimeOffset? LastAt, int? Undelivered);

/// <summary>For the watch of the server (administration.md, rule 34).</summary>
public interface IPaymentWatch
{
    /// <summary>Asks Stripe; null while it is not plugged.</summary>
    Task<PaymentNotices?> ReadAsync(CancellationToken cancellationToken = default);
}
