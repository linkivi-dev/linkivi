namespace Linkivi.Organizations.Contracts;

/// <summary>What a screen adds to the subscription of the current organization (facturation.md, rule 12).</summary>
public interface IScreenBilling
{
    /// <summary>
    /// The price excluding VAT a screen adds per month, in CHF, when the organization pays by card and the person is its owner; null otherwise.
    /// </summary>
    Task<decimal?> ScreenPriceAsync(CancellationToken cancellationToken = default);
}
