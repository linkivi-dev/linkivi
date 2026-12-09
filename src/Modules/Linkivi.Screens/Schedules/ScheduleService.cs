using Linkivi.Screens.Pages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Linkivi.Screens.Schedules;

/// <summary>A schedule as the page shows it (ecrans.md, rules 33, 34 and 39).</summary>
public sealed record ScheduleView(
    PlaylistSchedule Schedule, string Playlist, int Color, bool CanChange, bool Ended, IReadOnlyList<string> Screens, string? Before,
    DateTime? RunningUntil);

/// <summary>The schedules the person sees, with what they are read against.</summary>
internal sealed record ScheduleBoard(IReadOnlyList<ScheduleView> Schedules, IReadOnlyList<Screen> Screens, ScreenDirectory.Snapshot Snapshot);

/// <summary>
/// The schedules of the organization (ecrans.md, rules 31 to 40; ADR 0020): created, changed, paused, moved and deleted by
/// those who may; every change waits for « Publier » on the screens whose agenda it changes.
/// </summary>
internal sealed class ScheduleService(ScreensDbContext db, ScreenAccess access, ScreenDirectory directory, IStringLocalizer<ScreenText> text)
{
    /// <summary>Days an ended schedule stays in grey before it goes (rule 39).</summary>
    public const int KeptDays = 30;

    public async Task<ScheduleBoard> ListAsync(CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var limit = (await directory.ReadAsync(cancellationToken).ConfigureAwait(false)).Today.AddDays(-KeptDays);
        await db.Schedules.Where(s => s.To < limit).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var screens = await db.Screens.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        var ordered = Ordered(snapshot.Schedules);
        var colors = ordered.Select((s, i) => (s.Id, i)).ToDictionary(x => x.Id, x => x.i);
        var views = ordered.Where(s => Name(s, snapshot) is not null && Sees(s, screens, snapshot)).Select(s =>
        {
            var aimed = screens.Where(x => s.Covers(x.Id, snapshot.ZoneOf(x))).ToList();
            var before = ordered.TakeWhile(o => o.Id != s.Id)
                .FirstOrDefault(o => Active(o, snapshot) && Active(s, snapshot) && !BothSleep(o, s) && aimed.Any(x => o.Covers(x.Id, snapshot.ZoneOf(x))) && ScheduleRules.Overlap(o.Slot, s.Slot));
            return new ScheduleView(
                s, Name(s, snapshot)!, colors[s.Id], CanChange(s, screens, snapshot), s.Slot.EndedBefore(snapshot.Today),
                aimed.Where(x => access.Sees(snapshot.ZoneOf(x))).Select(x => x.Name).Order(StringComparer.CurrentCultureIgnoreCase).ToList(),
                before is null ? null : Name(before, snapshot),
                s.Paused || aimed.Count == 0 ? null : ScheduleRules.RunningUntil(s.Slot, snapshot.Local));
        }).ToList();
        return new ScheduleBoard(views, screens.Where(s => access.Sees(snapshot.ZoneOf(s))).ToList(), snapshot);
    }

    /// <summary>
    /// Creates a schedule at the top of the list, or changes one. Returns the name of a playlist it overlaps on a common screen
    /// (rule 34), for the confirmation.
    /// </summary>
    public async Task<(ScheduleOutcome Outcome, Guid Id, string? Overlaps)> SaveAsync(Guid? id, ScheduleInput input, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        if (ScheduleRules.Check(input) is not ScheduleOutcome.Done and var refused)
        {
            return (refused, Guid.Empty, null);
        }

        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var screens = await db.Screens.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        if ((input.Kind == ScheduleKind.List && snapshot.PlaylistOf(input.PlaylistId) is null) || (input.Kind == ScheduleKind.Scene && snapshot.SceneOf(input.SceneId) is null))
        {
            return (ScheduleOutcome.PlaylistMissing, Guid.Empty, null);
        }

        var schedule = id is { } existing ? await db.Schedules.SingleOrDefaultAsync(s => s.Id == existing, cancellationToken).ConfigureAwait(false) : null;
        if (id is not null && schedule is null)
        {
            return (ScheduleOutcome.NotFound, Guid.Empty, null);
        }

        if (schedule is not null && !CanChange(schedule, screens, snapshot))
        {
            return (ScheduleOutcome.NotAllowed, Guid.Empty, null);
        }

        var targets = input.Target == ScheduleTarget.All ? [] : input.Targets.Distinct().ToArray();
        var known = input.Target == ScheduleTarget.Zones ? snapshot.Zones.Select(z => z.Id) : screens.Select(s => s.Id);
        if (!targets.All(known.Contains))
        {
            return (ScheduleOutcome.TargetsMissing, Guid.Empty, null);
        }

        if (schedule is null)
        {
            schedule = new PlaylistSchedule
            {
                Id = Guid.CreateVersion7(),
                Rank = snapshot.Schedules.Count == 0 ? 0 : snapshot.Schedules.Min(s => s.Rank) - 1,
                CreatedAt = snapshot.Now,
            };
            db.Schedules.Add(schedule);
        }

        (schedule.Kind, schedule.PlaylistId, schedule.Target, schedule.Targets) =
            (input.Kind, input.Kind == ScheduleKind.List ? input.PlaylistId : null, input.Target, targets);
        schedule.SceneId = input.Kind == ScheduleKind.Scene ? input.SceneId : null;
        (schedule.Days, schedule.Start, schedule.End, schedule.From, schedule.To) = (input.Days & AgendaSlot.AllDays, input.Start, input.End, input.From, input.To);
        if (!CanChange(schedule, screens, snapshot))
        {
            db.ChangeTracker.Clear();
            return (ScheduleOutcome.NotAllowed, Guid.Empty, null);
        }

        if (snapshot.SceneOf(schedule.SceneId) is { } scene && screens.Any(x => schedule.Covers(x.Id, snapshot.ZoneOf(x)) && x.Orientation != scene.Orientation))
        {
            db.ChangeTracker.Clear();
            return (ScheduleOutcome.SceneFormat, Guid.Empty, null);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        var aimed = screens.Where(x => schedule.Covers(x.Id, snapshot.ZoneOf(x))).ToList();
        var other = snapshot.Schedules.Where(o => o.Id != schedule.Id && !o.Paused && !o.Slot.EndedBefore(snapshot.Today) && !BothSleep(o, schedule))
            .FirstOrDefault(o => aimed.Any(x => o.Covers(x.Id, snapshot.ZoneOf(x))) && ScheduleRules.Overlap(o.Slot, schedule.Slot));
        return (ScheduleOutcome.Done, schedule.Id, other is null ? null : Name(other, snapshot));
    }

    public Task<ScheduleOutcome> PauseAsync(Guid id, bool paused, CancellationToken cancellationToken = default) =>
        ChangeAsync(id, (schedule, _) => schedule.Paused = paused, cancellationToken);

    /// <summary>Swaps the schedule with the one above it (up) or below it in the whole list (rule 34).</summary>
    public Task<ScheduleOutcome> MoveAsync(Guid id, bool up, CancellationToken cancellationToken = default) =>
        ChangeAsync(id, (schedule, all) =>
        {
            var ordered = Ordered(all);
            var index = ordered.IndexOf(schedule) + (up ? -1 : 1);
            if (index >= 0 && index < ordered.Count)
            {
                ordered.Remove(schedule);
                ordered.Insert(index, schedule);
                for (var i = 0; i < ordered.Count; i++)
                {
                    ordered[i].Rank = i;
                }
            }
        }, cancellationToken);

    public Task<ScheduleOutcome> DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        ChangeAsync(id, (schedule, _) => db.Schedules.Remove(schedule), cancellationToken);

    private async Task<ScheduleOutcome> ChangeAsync(Guid id, Action<PlaylistSchedule, List<PlaylistSchedule>> change, CancellationToken cancellationToken)
    {
        access.DemandEdit();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var screens = await db.Screens.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        var all = await db.Schedules.ToListAsync(cancellationToken).ConfigureAwait(false);
        if (all.FirstOrDefault(s => s.Id == id) is not { } schedule)
        {
            return ScheduleOutcome.NotFound;
        }

        if (!CanChange(schedule, screens, snapshot))
        {
            return ScheduleOutcome.NotAllowed;
        }

        change(schedule, all);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ScheduleOutcome.Done;
    }

    /// <summary>« Veille » for a sleep (rule 43), else the name of its playlist or scene; null when it is gone.</summary>
    private string? Name(PlaylistSchedule schedule, ScreenDirectory.Snapshot snapshot) => schedule.Kind switch
    {
        ScheduleKind.Sleep => text["Sleep"],
        ScheduleKind.Scene => snapshot.SceneOf(schedule.SceneId)?.Name,
        _ => snapshot.PlaylistOf(schedule.PlaylistId)?.Name,
    };

    /// <summary>The order of priority: the lowest rank first, then the newest (rule 34).</summary>
    private static List<PlaylistSchedule> Ordered(IEnumerable<PlaylistSchedule> schedules) =>
        schedules.OrderBy(s => s.Rank).ThenByDescending(s => s.CreatedAt).ToList();

    /// <summary>Two sleeps that meet change nothing: no warning (rule 42).</summary>
    private static bool BothSleep(PlaylistSchedule a, PlaylistSchedule b) => a.Kind == ScheduleKind.Sleep && b.Kind == ScheduleKind.Sleep;

    private static bool Active(PlaylistSchedule schedule, ScreenDirectory.Snapshot snapshot) =>
        !schedule.Paused && !schedule.Slot.EndedBefore(snapshot.Today);

    /// <summary>A person sees the schedules that touch a screen or a zone of theirs (rule 40).</summary>
    private bool Sees(PlaylistSchedule schedule, List<Screen> screens, ScreenDirectory.Snapshot snapshot) =>
        access.CanManage || schedule.Target == ScheduleTarget.All
        || (schedule.Target == ScheduleTarget.Zones && schedule.Targets.Any(access.Sees))
        || screens.Any(s => access.Sees(snapshot.ZoneOf(s)) && schedule.Covers(s.Id, snapshot.ZoneOf(s)));

    /// <summary>The owner and the administrators change any schedule; an editor those aimed only at their zones (rule 40).</summary>
    private bool CanChange(PlaylistSchedule schedule, List<Screen> screens, ScreenDirectory.Snapshot snapshot) =>
        access.CanEdit && (access.CanManage || schedule.Target switch
        {
            ScheduleTarget.All => false,
            ScheduleTarget.Zones => schedule.Targets.All(access.Sees),
            _ => schedule.Targets.All(id => screens.FirstOrDefault(s => s.Id == id) is { } screen && access.Sees(snapshot.ZoneOf(screen))),
        });
}
