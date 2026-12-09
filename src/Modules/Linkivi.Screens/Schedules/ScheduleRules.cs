namespace Linkivi.Screens.Schedules;

/// <summary>What « Programmer » asks for (ecrans.md, rule 32).</summary>
internal sealed record ScheduleInput(
    ScheduleKind Kind, Guid? PlaylistId, ScheduleTarget Target, IReadOnlyList<Guid> Targets, int Days, int Start, int End, DateOnly? From, DateOnly? To)
{
    /// <summary>The scene shown, for <see cref="ScheduleKind.Scene"/> (scenes.md, rule 13).</summary>
    public Guid? SceneId { get; init; }
}

internal enum ScheduleOutcome
{
    Done,
    NotFound,
    NotAllowed,
    PlaylistMissing,
    TargetsMissing,
    DaysMissing,
    HoursInvalid,
    PeriodInvalid,

    /// <summary>A screen aimed at is not of the scene's format (scenes.md, rule 13).</summary>
    SceneFormat,
}

/// <summary>Rules on schedules that need no database: checks, overlaps, the end of a running slot.</summary>
internal static class ScheduleRules
{
    /// <summary>A Monday: the reference week where two slots are compared.</summary>
    private static readonly DateTime Week = new(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);

    public static ScheduleOutcome Check(ScheduleInput input) => input switch
    {
        { Kind: ScheduleKind.List, PlaylistId: null } or { Kind: ScheduleKind.Scene, SceneId: null } => ScheduleOutcome.PlaylistMissing,
        { Target: not ScheduleTarget.All, Targets.Count: 0 } => ScheduleOutcome.TargetsMissing,
        { Days: var days } when (days & AgendaSlot.AllDays) == 0 => ScheduleOutcome.DaysMissing,
        { Start: < 0 or >= AgendaSlot.DayMinutes } or { End: <= 0 or > AgendaSlot.DayMinutes } => ScheduleOutcome.HoursInvalid,
        { Start: var start, End: var end } when start == end => ScheduleOutcome.HoursInvalid,
        { From: { } from, To: { } to } when to < from => ScheduleOutcome.PeriodInvalid,
        _ => ScheduleOutcome.Done,
    };

    /// <summary>Whether two slots can apply at the same moment: a common minute of the week, and periods that meet.</summary>
    public static bool Overlap(AgendaSlot a, AgendaSlot b)
    {
        if ((a.To is { } aTo && b.From is { } bFrom && aTo < bFrom) || (b.To is { } bTo && a.From is { } aFrom && bTo < aFrom))
        {
            return false;
        }

        var x = a with { From = null, To = null };
        var y = b with { From = null, To = null };
        for (var minute = 0; minute < 7 * AgendaSlot.DayMinutes; minute += 5)
        {
            var at = Week.AddMinutes(minute);
            if (x.AppliesAt(at) && y.AppliesAt(at))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The minutes of a week when at least one of these slots applies, periods aside (rule 42).</summary>
    public static int WeekMinutes(IReadOnlyList<AgendaSlot> slots)
    {
        var plain = slots.Select(s => s with { From = null, To = null }).ToList();
        var minutes = 0;
        for (var minute = 0; minute < 7 * AgendaSlot.DayMinutes; minute++)
        {
            var at = Week.AddMinutes(minute);
            if (plain.Any(s => s.AppliesAt(at)))
            {
                minutes++;
            }
        }

        return minutes;
    }

    /// <summary>When a slot that applies at <paramref name="local"/> stops, looking a week ahead; null when it does not apply.</summary>
    public static DateTime? RunningUntil(AgendaSlot slot, DateTime local)
    {
        var start = new DateTime(local.Year, local.Month, local.Day, local.Hour, local.Minute, 0, DateTimeKind.Unspecified);
        if (!slot.AppliesAt(start))
        {
            return null;
        }

        for (var i = 1; i <= 7 * AgendaSlot.DayMinutes; i++)
        {
            if (!slot.AppliesAt(start.AddMinutes(i)))
            {
                return start.AddMinutes(i);
            }
        }

        return null;
    }
}
