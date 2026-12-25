using Linkivi.Organizations.Contracts;
using Linkivi.Playlists.Contracts;
using Linkivi.Screens.Pages;
using Linkivi.Screens.Scenes;
using Linkivi.Screens.Schedules;
using Linkivi.Screens.Widgets;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens;

/// <summary>
/// What a screen is read against: the zones of the organization, the published playlists and the schedules, in the
/// company's time zone. A screen whose zone was deleted stands in the default zone (organisations.md, rule 21).
/// </summary>
internal sealed class ScreenDirectory(
    IOrganizationDirectory organizations, IPublishedPlaylists playlists, IInstalledApplications applications, ICompositionCatalog compositions, ScreensDbContext db,
    TimeProvider clock)
{
    public static readonly TimeSpan OnlineFor = TimeSpan.FromSeconds(90);

    /// <summary>A sleeping screen gives a sign of life every 5 minutes (rule 44).</summary>
    public static readonly TimeSpan AsleepFor = Contracts.IScreenCensus.OfflineAfter;

    public async Task<Snapshot> ReadAsync(CancellationToken cancellationToken = default)
    {
        var zones = await organizations.ZonesAsync(cancellationToken).ConfigureAwait(false);
        var published = await playlists.ListAsync(cancellationToken).ConfigureAwait(false);
        var schedules = await db.Schedules.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        var widgets = await db.PlacedWidgets.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        var kinds = await db.EnabledWidgets.AsNoTracking().Select(e => e.Kind).ToListAsync(cancellationToken).ConfigureAwait(false);
        var enabled = WidgetRules.Usable(kinds, await WidgetRules.OfferedAsync(applications, cancellationToken).ConfigureAwait(false));
        var zone = ScreenFormat.Zone((await organizations.CurrentAsync(cancellationToken).ConfigureAwait(false))?.TimeZone);
        var scenes = await db.Scenes.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        var fixedPages = scenes.SelectMany(s => s.FixedMedia).Where(f => f is { Composition: true }).Select(f => f!.Id).ToList();
        var pages = fixedPages.Count == 0 ? new Dictionary<Guid, PublishedContent>()
            : await compositions.ContentsAsync(fixedPages, SceneRules.FixedSeconds, cancellationToken).ConfigureAwait(false);
        return new Snapshot(zones, published, clock.GetUtcNow()) { Schedules = schedules, TimeZone = zone, Widgets = widgets, Enabled = enabled, Scenes = scenes, Pages = pages };
    }

    public sealed record Snapshot(IReadOnlyList<ZoneSummary> Zones, IReadOnlyList<PlaylistSummary> Playlists, DateTimeOffset Now)
    {
        public IReadOnlyList<PlaylistSchedule> Schedules { get; init; } = [];

        public TimeZoneInfo TimeZone { get; init; } = TimeZoneInfo.Utc;

        public IReadOnlyList<PlacedWidget> Widgets { get; init; } = [];

        public IReadOnlyList<Scene> Scenes { get; init; } = [];

        /// <summary>The compositions the fixed parts of the scenes show, as « Publier » freezes them (scenes.md, rule 7 bis).</summary>
        public IReadOnlyDictionary<Guid, PublishedContent> Pages { get; init; } = new Dictionary<Guid, PublishedContent>();

        /// <summary>The kinds of widgets the company keeps on (applications.md, rule 21).</summary>
        public IReadOnlySet<WidgetKind> Enabled { get; init; } = new HashSet<WidgetKind>();

        /// <summary>The widgets « Publier » would give the screen (ecrans.md, rule 50).</summary>
        public IReadOnlyList<PlacedWidget> WidgetsOf(Screen screen) => WidgetRules.On(Widgets, Enabled, screen.Id);

        public string WidgetsTextOf(Screen screen) => WidgetRules.Write(WidgetsOf(screen));

        public Scene? SceneOf(Guid? sceneId) => sceneId is null ? null : Scenes.FirstOrDefault(s => s.Id == sceneId);

        /// <summary>
        /// The scenes « Publier » would give the screen: the one it shows, those it programs (scenes.md, rule 14) and those its playlists play as
        /// contents (rule 18).
        /// </summary>
        public IReadOnlyList<Scene> ScenesOf(Screen screen)
        {
            var shown = new[] { screen.SceneId }.Concat(AgendaOf(screen).Select(s => s.Scene)).OfType<Guid>().ToList();
            var lists = new[] { screen.PlaylistId }.Concat(AgendaOf(screen).Select(s => s.Playlist))
                .Concat(shown.Select(id => SceneOf(id)).OfType<Scene>().SelectMany(s => s.Parts).Cast<Guid?>());
            return shown.Concat(lists.SelectMany(p => PlaylistOf(p)?.Scenes ?? [])).Distinct().Select(id => SceneOf(id)).OfType<Scene>().ToList();
        }

        /// <summary>A scene as « Publier » freezes it: its layout, the playlists of its parts that exist, its fixed media, its widgets (ADR 0027).</summary>
        public FrozenScene Freeze(Scene scene) =>
            new(scene.Id, scene.Layout, scene.Parts.Select(p => PlaylistOf(p) is not null ? p : null).ToList(),
                WidgetRules.Write(WidgetRules.OnScene(Widgets, Enabled, scene.Id)), scene.Fixed.Any(f => f is not null) ? scene.FixedMedia.Select(Frozen).ToList() : null);

        /// <summary>A fixed composition with its page and media as they are now; a media as it is.</summary>
        private FixedMedia? Frozen(FixedMedia? part) =>
            part is { Composition: true } && Pages.TryGetValue(part.Id, out var page) ? part with { Page = page.Page, Media = page.Media } : part;

        public string ScenesTextOf(Screen screen) => SceneRules.Write(ScenesOf(screen).Select(Freeze).ToList());

        /// <summary>The playlists of the parts of the scenes the screen would get.</summary>
        private IEnumerable<Guid> PartsOf(Screen screen) => ScenesOf(screen).SelectMany(s => s.Parts).OfType<Guid>();
        /// <summary>The company's local time now.</summary>
        public DateTime Local => TimeZoneInfo.ConvertTime(Now, TimeZone).DateTime;

        /// <summary>A moment in the company's time.</summary>
        public DateTime At(DateTimeOffset moment) => TimeZoneInfo.ConvertTime(moment, TimeZone).DateTime;

        public DateOnly Today => DateOnly.FromDateTime(Local);

        public Guid ZoneOf(Screen screen) =>
            Zones.Any(z => z.Id == screen.ZoneId) ? screen.ZoneId : Zones.FirstOrDefault(z => z.IsDefault)?.Id ?? screen.ZoneId;

        /// <summary>Whether the zone of the screen plays in step (organisations.md, rule 21 bis).</summary>
        public bool SyncOf(Screen screen) => Zones.FirstOrDefault(z => z.Id == ZoneOf(screen))?.SyncScreens == true;

        public PlaylistSummary? PlaylistOf(Guid? playlistId) => Playlists.FirstOrDefault(p => p.Id == playlistId);

        /// <summary>The slots the screen would get from « Publier » (rule 36).</summary>
        public IReadOnlyList<AgendaSlot> AgendaOf(Screen screen) =>
            PlaylistSchedule.AgendaOf(
                Schedules.Where(s => s.Kind == ScheduleKind.Sleep || PlaylistOf(s.PlaylistId) is not null || (s.Kind == ScheduleKind.Scene && SceneOf(s.SceneId) is not null)),
                screen.Id, ZoneOf(screen), Today);

        public string AgendaTextOf(Screen screen) => Agenda.Write(AgendaOf(screen));

        /// <summary>What the device must show: the published name, playlist, format and agenda, and the playlists' published revisions.</summary>
        public string RevisionOf(Screen screen) =>
            ScreenRevision.Of(
                screen.PublishedName, screen.PublishedPlaylistId, PlaylistOf(screen.PublishedPlaylistId)?.Revision, screen.PublishedShape,
                screen.PublishedAgenda, p => PlaylistOf(p)?.Revision, screen.AwakeUntil, screen.PublishedWidgets, screen.PublishedSync,
                screen.PublishedSceneId, screen.PublishedScenes, ScreenRevision.Standby(screen, Now));

        /// <summary>
        /// Whether « Publier » would change what the screen shows (rules 17, 36 and 50): its name, playlist, format, agenda, widgets or zone synchronization, or the
        /// contents of a playlist it shows, changed since the last publication. A slot whose period is over does not count.
        /// </summary>
        public bool IsPending(Screen screen) =>
            screen.Name != screen.PublishedName || screen.PlaylistId != screen.PublishedPlaylistId
            || screen.SceneId != screen.PublishedSceneId || ScenesTextOf(screen) != screen.PublishedScenes
            || screen.Shape.LooksOtherThan(screen.PublishedShape)
            || ToSend(screen).Count > 0
            || AgendaTextOf(screen) != Agenda.Live(screen.PublishedAgenda, Today)
            || WidgetsTextOf(screen) != screen.PublishedWidgets
            || SyncOf(screen) != screen.PublishedSync;

        /// <summary>The playlists « Publier » would publish for this screen: its own and the programmed ones, when they changed.</summary>
        public HashSet<Guid> ToSend(Screen screen) =>
            new[] { screen.PlaylistId }.Concat(AgendaOf(screen).Select(s => s.Playlist)).Concat(PartsOf(screen).Cast<Guid?>())
                .Where(p => PlaylistOf(p)?.ToPublish == true).OfType<Guid>().ToHashSet();

        /// <summary>Every playlist the screen shows or will show once published, programmed ones included.</summary>
        public HashSet<Guid> Shows(Screen screen) =>
            new[] { screen.PlaylistId, screen.PublishedPlaylistId }.OfType<Guid>()
                .Concat(AgendaOf(screen).Select(s => s.Playlist).OfType<Guid>()).Concat(Agenda.Read(screen.PublishedAgenda).Select(s => s.Playlist).OfType<Guid>())
                .Concat(PartsOf(screen)).Concat(SceneRules.Read(screen.PublishedScenes).SelectMany(s => s.Parts).OfType<Guid>())
                .ToHashSet();

        /// <summary>The local moment « Rallumer » keeps the screen awake until, if still to come.</summary>
        public DateTime? AwakeOf(Screen screen) =>
            screen.AwakeUntil is { } until && until > Now ? TimeZoneInfo.ConvertTime(until, TimeZone).DateTime : null;

        /// <summary>Whether someone put the screen to sleep (rule 53), or its published agenda does now, « Rallumer » aside (rule 45).</summary>
        public bool IsAsleep(Screen screen) =>
            screen.SleepsByHand(Now) || IsProgrammedAsleep(screen);

        /// <summary>Whether the published agenda alone puts the screen to sleep now.</summary>
        public bool IsProgrammedAsleep(Screen screen) =>
            Agenda.At(Agenda.Read(screen.PublishedAgenda), Local, AwakeOf(screen)) is { IsSleep: true };

        /// <summary>When the published agenda next brings the screen back from a standby, in the company's time (rule 53); null without one.</summary>
        public DateTime? NextWakeOf(Screen screen) => Agenda.NextWake(Agenda.Read(screen.PublishedAgenda), Local);

        /// <summary>The moment of a time of the company; one that the change to summer time skips comes an hour later.</summary>
        public DateTimeOffset MomentOf(DateTime local) =>
            new(TimeZoneInfo.ConvertTimeToUtc(TimeZone.IsInvalidTime(local) ? local.AddHours(1) : local, TimeZone));

        public ScreenState StateOf(Screen screen, ScreenContact? contact) =>
            contact?.LastSeenAt is { } asleep && Now - asleep < AsleepFor && IsAsleep(screen) ? ScreenState.Asleep
            : contact?.LastSeenAt is not { } seen || Now - seen >= OnlineFor ? ScreenState.Offline
            : contact.ConfirmedRevision == RevisionOf(screen) ? ScreenState.Online
            : ScreenState.Updating;
    }
}
