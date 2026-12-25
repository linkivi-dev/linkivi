using System.Text.Json;
using System.Text.Json.Serialization;

namespace Linkivi.Screens.Schedules;

/// <summary>
/// One slot of a screen's agenda (ecrans.md, rules 31 and 32; ADR 0020): this playlist on these days (bit 0 Monday to bit 6
/// Sunday), from <paramref name="Start"/> to <paramref name="End"/> minutes after midnight (0 and 1440 all day; an end before
/// the start goes past midnight), within the period, which counts on the day the slot starts. A slot without playlist puts the
/// screen to sleep (rule 41; ADR 0021), unless it shows a <see cref="Scene"/>.
/// </summary>
public sealed record AgendaSlot(Guid? Playlist, int Days, int Start, int End, DateOnly? From = null, DateOnly? To = null)
{
    public const int AllDays = 0b111_1111;

    public const int DayMinutes = 24 * 60;

    /// <summary>The scene shown instead of a playlist (ADR 0027); null otherwise.</summary>
    public Guid? Scene { get; init; }

    public bool PassesMidnight => End <= Start;

    public bool IsSleep => Playlist is null && Scene is null;

    /// <summary>Whether a slot starts on this day: one of its days, within its period.</summary>
    public bool StartsOn(DateOnly day) =>
        (Days & (1 << Agenda.DayIndex(day))) != 0 && (From is null || From <= day) && (To is null || day <= To);

    /// <summary>Whether the slot applies at this local time of the company.</summary>
    public bool AppliesAt(DateTime local)
    {
        var day = DateOnly.FromDateTime(local);
        var minute = (local.Hour * 60) + local.Minute;
        return PassesMidnight
            ? (StartsOn(day) && minute >= Start) || (StartsOn(day.AddDays(-1)) && minute < End)
            : StartsOn(day) && minute >= Start && minute < End;
    }

    /// <summary>A slot whose period is over: it no longer counts (rule 39).</summary>
    public bool EndedBefore(DateOnly today) => To is { } to && to < today;
}

/// <summary>A screen's agenda: its slots, the first that applies wins (rule 34).</summary>
internal static class Agenda
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Monday 0 to Sunday 6.</summary>
    public static int DayIndex(DateOnly day) => ((int)day.DayOfWeek + 6) % 7;

    public static string Write(IReadOnlyList<AgendaSlot> slots) => slots.Count == 0 ? "" : JsonSerializer.Serialize(slots, Json);

    public static IReadOnlyList<AgendaSlot> Read(string? agenda) =>
        string.IsNullOrEmpty(agenda) ? [] : JsonSerializer.Deserialize<List<AgendaSlot>>(agenda, Json) ?? [];

    /// <summary>The slots still to come or running on <paramref name="today"/>: what is compared to know if a screen waits.</summary>
    public static string Live(string? agenda, DateOnly today) => Write(Read(agenda).Where(s => !s.EndedBefore(today)).ToList());

    /// <summary>
    /// The slot that applies at this local time, or null for the screen's own playlist. Before <paramref name="awake"/>, sleep slots
    /// are skipped: the screen was switched back on (rule 46).
    /// </summary>
    public static AgendaSlot? At(IReadOnlyList<AgendaSlot> slots, DateTime local, DateTime? awake = null) =>
        slots.FirstOrDefault(s => (!s.IsSleep || awake is not { } until || local >= until) && s.AppliesAt(local));

    /// <summary>
    /// The changes of the next <paramref name="minutes"/>, minute by minute from <paramref name="local"/>: when the slot that applies
    /// changes, and to which (null: the screen's own playlist). The first entry is what applies now.
    /// </summary>
    public static IReadOnlyList<(DateTime At, AgendaSlot? Slot)> Changes(IReadOnlyList<AgendaSlot> slots, DateTime local, int minutes, DateTime? awake = null)
    {
        var start = new DateTime(local.Year, local.Month, local.Day, local.Hour, local.Minute, 0, DateTimeKind.Unspecified);
        var changes = new List<(DateTime, AgendaSlot?)> { (start, At(slots, start, awake)) };
        for (var i = 1; i <= minutes; i++)
        {
            var at = start.AddMinutes(i);
            var slot = At(slots, at, awake);
            if (slot != changes[^1].Item2)
            {
                changes.Add((at, slot));
            }
        }

        return changes;
    }

    /// <summary>
    /// When the agenda next brings the screen back from a programmed standby, the one under way or the next one (rule 53); null when none ends
    /// within eight days, a whole week from any moment.
    /// </summary>
    public static DateTime? NextWake(IReadOnlyList<AgendaSlot> slots, DateTime local)
    {
        if (!slots.Any(s => s.IsSleep))
        {
            return null;
        }

        var changes = Changes(slots, local, 8 * AgendaSlot.DayMinutes);
        return changes.Zip(changes.Skip(1)).Where(c => c.First.Slot is { IsSleep: true } && c.Second.Slot is not { IsSleep: true })
            .Select(c => (DateTime?)c.Second.At).FirstOrDefault();
    }
}
