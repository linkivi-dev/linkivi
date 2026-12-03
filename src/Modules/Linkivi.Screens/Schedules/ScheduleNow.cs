namespace Linkivi.Screens.Schedules;

/// <summary>A change of what a screen shows: from <paramref name="At"/>, this playlist (null: none, the neutral screen).</summary>
public sealed record AgendaChange(DateTime At, string? Playlist, bool Programmed, bool Sleep = false);

/// <summary>
/// What a screen shows now and next, from its published agenda, in the company's time (ecrans.md, rule 37): the first change
/// is now, the next ones within 24 hours.
/// </summary>
public sealed record ScheduleNow(IReadOnlyList<AgendaChange> Changes)
{
    /// <summary>Until when « Rallumer » keeps the screen awake through a sleep that would apply now (rule 46).</summary>
    public DateTime? AwakeUntil { get; init; }

    public AgendaChange Current => Changes[0];

    public DateTime? Until => Changes.Count > 1 ? Changes[1].At : null;

    public IEnumerable<AgendaChange> Next => Changes.Skip(1);

    /// <summary>Null for a screen without schedules.</summary>
    internal static ScheduleNow? Of(Screen screen, ScreenDirectory.Snapshot snapshot) =>
        Agenda.Read(screen.PublishedAgenda) is { Count: > 0 } slots
            ? new(Read(screen, snapshot, slots, snapshot.Local, AgendaSlot.DayMinutes))
            {
                AwakeUntil = snapshot.AwakeOf(screen) is { } awake && Agenda.At(slots, snapshot.Local) is { IsSleep: true } ? awake : null,
            }
            : null;

    /// <summary>Today from midnight, segment by segment, for the screen's window (rule 37).</summary>
    internal static IReadOnlyList<AgendaChange> Today(Screen screen, ScreenDirectory.Snapshot snapshot) =>
        Agenda.Read(screen.PublishedAgenda) is { Count: > 0 } slots
            ? Read(screen, snapshot, slots, snapshot.Local.Date, AgendaSlot.DayMinutes - 1)
            : [];

    private static List<AgendaChange> Read(Screen screen, ScreenDirectory.Snapshot snapshot, IReadOnlyList<AgendaSlot> slots, DateTime from, int minutes) =>
        Agenda.Changes(slots, from, minutes, snapshot.AwakeOf(screen))
            .Select(c => c.Slot is { } slot
                ? new AgendaChange(c.At, slot.IsSleep ? null : snapshot.PlaylistOf(slot.Playlist)?.Name, true, slot.IsSleep)
                : new AgendaChange(c.At, snapshot.PlaylistOf(screen.PublishedPlaylistId)?.Name, false))
            .ToList();
}
