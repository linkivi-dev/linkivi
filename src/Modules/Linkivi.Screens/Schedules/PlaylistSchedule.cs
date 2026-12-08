using Linkivi.Modularity;

namespace Linkivi.Screens.Schedules;

/// <summary>What a schedule does: show a playlist, or put the screens to sleep (rule 41).</summary>
public enum ScheduleKind
{
    List,
    Sleep,

    /// <summary>A scene instead of a playlist (scenes.md, rule 13; ADR 0027).</summary>
    Scene,
}

/// <summary>Which screens a schedule aims at (rule 32).</summary>
public enum ScheduleTarget
{
    All,
    Zones,
    Screens,
}

/// <summary>
/// A playlist that replaces the screens' own on some days, at some hours, during a period (ecrans.md, rules 31 to 40;
/// ADR 0020). The lowest rank wins when two apply at once.
/// </summary>
public sealed class PlaylistSchedule : IOrganizationOwned
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public ScheduleKind Kind { get; set; }

    /// <summary>Null for a sleep or a scene.</summary>
    public Guid? PlaylistId { get; set; }

    /// <summary>The scene shown, for <see cref="ScheduleKind.Scene"/>.</summary>
    public Guid? SceneId { get; set; }

    public ScheduleTarget Target { get; set; }

    /// <summary>The zones or the screens aimed at, as <see cref="Target"/> says; empty for all the screens.</summary>
    public Guid[] Targets { get; set; } = [];

    public int Days { get; set; } = AgendaSlot.AllDays;

    public int Start { get; set; }

    public int End { get; set; } = AgendaSlot.DayMinutes;

    public DateOnly? From { get; set; }

    public DateOnly? To { get; set; }

    public int Rank { get; set; }

    public bool Paused { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public AgendaSlot Slot => new(Kind == ScheduleKind.List ? PlaylistId : null, Days, Start, End, From, To) { Scene = Kind == ScheduleKind.Scene ? SceneId : null };

    /// <summary>Whether it aims at this screen, which stands in <paramref name="zone"/>.</summary>
    public bool Covers(Guid screen, Guid zone) => Target switch
    {
        ScheduleTarget.All => true,
        ScheduleTarget.Zones => Targets.Contains(zone),
        _ => Targets.Contains(screen),
    };

    /// <summary>The agenda of a screen from the schedules of its organization: active ones, still running, by rank.</summary>
    public static IReadOnlyList<AgendaSlot> AgendaOf(IEnumerable<PlaylistSchedule> schedules, Guid screen, Guid zone, DateOnly today) =>
        schedules.Where(s => !s.Paused && !s.Slot.EndedBefore(today) && s.Covers(screen, zone))
            .OrderBy(s => s.Rank).ThenByDescending(s => s.CreatedAt)
            .Select(s => s.Slot).ToList();
}
