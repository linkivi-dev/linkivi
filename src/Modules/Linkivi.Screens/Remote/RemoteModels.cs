using Linkivi.Playlists.Contracts;

namespace Linkivi.Screens.Remote;

/// <summary>What an action is asked on: a screen, or every screen of a zone (ecrans.md, rule 52).</summary>
public sealed record RemoteTarget(Guid Id, bool IsZone)
{
    public static RemoteTarget Screen(Guid id) => new(id, false);

    public static RemoteTarget Zone(Guid id) => new(id, true);
}

/// <summary>When a standby asked by hand ends (ecrans.md, rule 53).</summary>
public enum SleepEnd
{
    /// <summary>When someone wakes the screen, whatever its schedules.</summary>
    Woken,

    /// <summary>Tomorrow morning.</summary>
    Morning,

    /// <summary>When the screen's schedules next bring it back from a standby; a screen without any waits for someone.</summary>
    Schedule,
}

/// <summary>
/// What an action did: on how many screens, how many offline ones of the zone were left out, the screen outside the person's zones that refused a
/// publication (rule 19), or what a publication would send, to be confirmed first (rule 57).
/// </summary>
internal sealed record RemoteResult(ScreenOutcome Outcome, int Count = 0, int Offline = 0, string? Outside = null)
{
    public PendingPublication? Pending { get; init; }
}

/// <summary>What waits for « Publier » on a screen.</summary>
public enum WaitingChange
{
    Name,
    Playlist,
    PlaylistContents,
    Scene,
    Format,
    Schedules,
    Widgets,
    Synchronization,
}

/// <summary>A change that waits; <paramref name="Name"/> is the playlist or the scene concerned, if any.</summary>
public sealed record ScreenChange(WaitingChange Kind, string? Name = null)
{
    internal static IReadOnlyList<ScreenChange> Of(Screen screen, ScreenDirectory.Snapshot snapshot)
    {
        var changes = new List<ScreenChange>();
        void Add(bool changed, WaitingChange kind, string? name = null)
        {
            if (changed)
            {
                changes.Add(new(kind, name));
            }
        }

        Add(screen.Name != screen.PublishedName, WaitingChange.Name, screen.Name);
        Add(screen.PlaylistId != screen.PublishedPlaylistId && screen.SceneId is null, WaitingChange.Playlist, snapshot.PlaylistOf(screen.PlaylistId)?.Name);
        Add(
            screen.SceneId != screen.PublishedSceneId ? screen.SceneId is not null : snapshot.ScenesTextOf(screen) != screen.PublishedScenes,
            WaitingChange.Scene, snapshot.SceneOf(screen.SceneId)?.Name);
        changes.AddRange(snapshot.ToSend(screen).Select(p => new ScreenChange(WaitingChange.PlaylistContents, snapshot.PlaylistOf(p)?.Name)));
        Add(screen.Shape.LooksOtherThan(screen.PublishedShape), WaitingChange.Format);
        Add(snapshot.AgendaTextOf(screen) != Schedules.Agenda.Live(screen.PublishedAgenda, snapshot.Today), WaitingChange.Schedules);
        Add(snapshot.WidgetsTextOf(screen) != screen.PublishedWidgets, WaitingChange.Widgets);
        Add(snapshot.SyncOf(screen) != screen.PublishedSync, WaitingChange.Synchronization);
        return changes;
    }
}

/// <summary>
/// What « Forcer publier » would send (rule 57): the changes of each screen, the other screens that show a playlist to send, and the Canva designs
/// still in preparation.
/// </summary>
public sealed record PendingPublication(
    IReadOnlyList<(string Screen, IReadOnlyList<ScreenChange> Changes)> Screens, IReadOnlyList<string> Others, IReadOnlyList<PreparingContent> Preparing);

/// <summary>A standby asked by hand, in the company's time (rule 53); <paramref name="By"/> is null for a deleted account.</summary>
public sealed record HandSleep(DateTime Since, DateTime? Until, string? By)
{
    /// <summary>It started today: the time alone says when.</summary>
    public bool Today { get; init; }

    internal static HandSleep? Of(Screen screen, ScreenDirectory.Snapshot snapshot, Func<Guid, string?> nameOf)
    {
        if (!screen.SleepsByHand(snapshot.Now) || screen.SleepSince is not { } since)
        {
            return null;
        }

        var local = snapshot.At(since);
        return new(local, screen.SleepUntil is { } until ? snapshot.At(until) : null, screen.SleepBy is { } by ? nameOf(by) : null)
        {
            Today = DateOnly.FromDateTime(local) == snapshot.Today,
        };
    }
}

/// <summary>One of the last actions of a screen (rule 52), in the company's time.</summary>
public sealed record RemoteLine(DateTime At, bool Today, RemoteAction Action, CommandState State, string? By, string? Version = null);

/// <summary>What the « À distance » tab shows of a screen.</summary>
public sealed record RemoteView(bool Offered, IReadOnlyList<RemoteLine> Lines)
{
    /// <summary>How many changes wait for « Publier ».</summary>
    public int Waiting { get; init; }

    public DateTime? PublishedAt { get; init; }

    public bool PublishedToday { get; init; }

    /// <summary>A forced publication on its way: from 0 to 99 %; null when there is none.</summary>
    public int? Refresh { get; init; }

    /// <summary>Something is still to come: the tab looks again by itself.</summary>
    public bool Moving => Refresh is not null || Lines.Any(l => l.State == CommandState.Sent);
}
