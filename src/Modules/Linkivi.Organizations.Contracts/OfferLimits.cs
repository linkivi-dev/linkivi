namespace Linkivi.Organizations.Contracts;

/// <summary>
/// What an offer accepts (facturation.md, rule 19; ADR 0042): the weight and the length of a video, and the storage of the whole company, never
/// per screen. Null: the offer has no limit (On premise).
/// </summary>
public sealed record OfferLimits(Plan Plan, long? VideoBytes, int? VideoSeconds, long? StorageBytes);

/// <summary>
/// What the person may do about a limit (facturation.md, rule 23): <paramref name="UpgradeUrl"/> takes a higher offer, <paramref name="StorageUrl"/>
/// adds storage, both for the owner only and null when there is nothing to buy; everyone else is told the name of the owner.
/// </summary>
public sealed record OfferBuyer(bool IsOwner, string? OwnerName, string? UpgradeUrl, string? StorageUrl);

public interface IOfferLimits
{
    /// <summary>The limits of the current organization, the storage bought and given included; null when no organization is current.</summary>
    Task<OfferLimits?> CurrentAsync(CancellationToken cancellationToken = default);

    /// <summary>The trial, Essential and Pro as they are sold, without extra storage, the smallest first.</summary>
    Task<IReadOnlyList<OfferLimits>> OffersAsync(CancellationToken cancellationToken = default);

    Task<OfferBuyer> BuyerAsync(CancellationToken cancellationToken = default);
}
