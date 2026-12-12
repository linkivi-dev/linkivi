namespace Linkivi.Organizations.Contracts;

/// <summary>Why an organization is suspended (facturation.md, rule 4; administration.md, rule 6).</summary>
public enum Suspension
{
    None,
    FreeEnded,
    Team,
}

/// <summary>
/// The offer of an organization and where it stands (facturation.md, rules 1 to 4): the end of Free, a suspension, and the day its data
/// is erased when Free ended without a paid offer.
/// </summary>
public sealed record OfferStatus(Plan Plan, DateTimeOffset? FreeEndsAt, Suspension Suspension, DateTimeOffset? SuspendedAt)
{
    /// <summary>How long Free lasts for a new organization (rule 2).</summary>
    public const int FreeDays = 7;

    /// <summary>How long the data of an organization suspended at the end of Free is kept (rule 4).</summary>
    public const int KeptDays = 30;

    public bool Suspended => Suspension != Suspension.None;

    /// <summary>When the data is erased: only after the end of Free, never after a suspension by the team.</summary>
    public DateTimeOffset? ErasedAt => Suspension == Suspension.FreeEnded && SuspendedAt is { } at ? at.AddDays(KeptDays) : null;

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
