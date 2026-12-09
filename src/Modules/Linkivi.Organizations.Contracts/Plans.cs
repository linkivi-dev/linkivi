namespace Linkivi.Organizations.Contracts;

/// <summary>The offer of an organization (spec facturation.md, rules 1 to 3).</summary>
public enum Plan
{
    Free,
    Essential,
    Pro,
}

/// <summary>
/// What an offer allows (facturation.md, rule 2): a null number has no limit. <paramref name="MediaBytes"/> counts the files of the media
/// library; <paramref name="Scenes"/> says whether scenes, and so the split of a screen, are offered.
/// </summary>
public sealed record PlanLimits(Plan Plan, int? Screens, long? MediaBytes, int? MediaCount, int? Playlists, int? Compositions, bool Scenes)
{
    public static PlanLimits Free { get; } = new(Plan.Free, 1, 150L * 1024 * 1024, 30, 10, 10, Scenes: false);

    public static PlanLimits For(Plan plan) => plan == Plan.Free ? Free : new(plan, null, null, null, null, null, Scenes: true);

    /// <summary>True when one more would go past <paramref name="limit"/>.</summary>
    public static bool Full(int? limit, int count) => limit is { } most && count >= most;

    /// <summary>A share of a limit from 0 to 1; 0 without limit. From 0.8 the pages warn (rule 4).</summary>
    public static double Share(long? limit, long used) => limit is { } most and > 0 ? Math.Min(1, (double)used / most) : 0;
}

/// <summary>The offer of the organization the request works in (facturation.md).</summary>
public interface IPlanLimits
{
    /// <summary>The limits of the current organization; those of Free when none is current.</summary>
    Task<PlanLimits> CurrentAsync(CancellationToken cancellationToken = default);
}
