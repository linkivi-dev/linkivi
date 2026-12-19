namespace Linkivi.Organizations.Contracts;

/// <summary>The subscriptions paid by card that still run (facturation.md, rule 16): changing Stripe's account or mode waits for none.</summary>
public interface ICardSubscriptions
{
    Task<int> RunningAsync(CancellationToken cancellationToken = default);
}
