namespace Linkivi.Organizations.Contracts;

/// <summary>Why an organization is suspended (facturation.md, rule 4; administration.md, rule 6).</summary>
public enum Suspension
{
    None,
    FreeEnded,
    Team,

    /// <summary>The paid subscription ended: unpaid for 14 days, or cancelled and come to its end (rules 13 and 14).</summary>
    PaymentEnded,
}

/// <summary>
/// The offer of an organization and where it stands (facturation.md, rules 1 to 4): the end of Free, a suspension, and the day its data
/// is erased when Free ended without a paid offer.
/// </summary>
public sealed record OfferStatus(
    Plan Plan, DateTimeOffset? FreeEndsAt, Suspension Suspension, DateTimeOffset? SuspendedAt, DateTimeOffset? PaymentFailedAt = null)
{
    /// <summary>How long Free lasts for a new organization (rule 2).</summary>
    public const int FreeDays = 7;

    /// <summary>How long the data of an organization suspended at the end of Free is kept (rule 4).</summary>
    public const int KeptDays = 30;

    /// <summary>How long a refused payment may wait for a new card before the company is suspended (rule 13).</summary>
    public const int PaymentGraceDays = 14;

    public bool Suspended => Suspension != Suspension.None;

    /// <summary>When the data is erased: after the end of Free or of a subscription, never after a suspension by the team.</summary>
    public DateTimeOffset? ErasedAt =>
        Suspension is Suspension.FreeEnded or Suspension.PaymentEnded && SuspendedAt is { } at ? at.AddDays(KeptDays) : null;

    /// <summary>The last day to give a new card after a refused payment (rule 13); null when every payment went through.</summary>
    public DateTimeOffset? PaymentDueBy => !Suspended && PaymentFailedAt is { } failed ? failed.AddDays(PaymentGraceDays) : null;

    /// <summary>Whole days left before the end of Free, counted from <paramref name="now"/>; null when Free does not apply.</summary>
    public int? DaysLeft(DateTimeOffset now) =>
        Plan == Plan.Free && !Suspended && FreeEndsAt is { } end ? Math.Max(0, (int)Math.Ceiling((end - now).TotalDays)) : null;
}

/// <summary>The offer of the organization the request works in.</summary>
public interface IOffers
{
    /// <summary>Null when no organization is current.</summary>
    Task<OfferStatus?> CurrentAsync(CancellationToken cancellationToken = default);
}
