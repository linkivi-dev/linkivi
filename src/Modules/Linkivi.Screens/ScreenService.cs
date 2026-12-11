using Linkivi.Accounts.Contracts;
using Linkivi.Playlists.Contracts;
using Linkivi.Screens.Widgets;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens;

/// <summary>The screens of the current organization: list, read, change, delete (spec ecrans.md, rules 6 to 12).</summary>
internal sealed class ScreenService(
    ScreensDbContext db, ScreenAccess access, ScreenDirectory directory, IPublishedPlaylists playlists,
    IAccountDirectory accounts, ScreenSignals signals, WidgetService widgets, Scenes.ScenePreviews previews)
{
    /// <summary>How long « Rallumer » keeps a sleeping screen awake (rule 46).</summary>
    public static readonly TimeSpan AwakeFor = TimeSpan.FromHours(2);

    public async Task<ScreenChoices> ChoicesAsync(CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var scenes = snapshot.Scenes.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(s => Scenes.SceneService.ChoiceOf(s, snapshot)).ToList();
        return new ScreenChoices(snapshot.Zones.Where(z => access.Sees(z.Id)).ToList(), snapshot.Playlists) { Scenes = scenes };
    }

    /// <summary>The screens the person sees, grouped by zone, by name within a zone (rule 8); the page filters them.</summary>
    public async Task<ScreenListing> ListAsync(CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var screens = await db.Screens.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        var hasPending = screens.Any(s => s.ScheduledPublicationId is null && access.Sees(snapshot.ZoneOf(s)) && snapshot.IsPending(s));
        var held = ScreenPublishing.Held(screens, snapshot);
        var scheduled = await db.Publications.AsNoTracking().Where(p => p.State == PublicationState.Planned)
            .ToDictionaryAsync(p => p.Id, p => p.At, cancellationToken).ConfigureAwait(false);
        var contacts = await db.Contacts.AsNoTracking().ToDictionaryAsync(c => c.ScreenId, cancellationToken).ConfigureAwait(false);
        var previews = new Dictionary<Guid, Guid?>();
        foreach (var playlistId in screens.Select(s => Shown(s, snapshot)).OfType<Guid>().Distinct())
        {
            previews[playlistId] = await PreviewAsync(playlistId, cancellationToken).ConfigureAwait(false);
        }

        var groups = snapshot.Zones.Where(z => access.Sees(z.Id))
            .Select(zone => new ZoneGroup(zone, screens.Where(s => snapshot.ZoneOf(s) == zone.Id)
                .OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(s => s.PairedAt)
                .Select(s =>
                {
                    var contact = contacts.GetValueOrDefault(s.Id);
                    return new ScreenRow(
                        s.Id, s.Name, snapshot.StateOf(s, contact), DeviceOf(contact), snapshot.PlaylistOf(s.PlaylistId)?.Name,
                        s.Shape, Shown(s, snapshot) is { } id ? previews[id] : null, snapshot.IsPending(s),
                        s.ScheduledPublicationId is { } publication ? scheduled.GetValueOrDefault(publication) : null,
                        ScreenPublishing.IsHeld(s, snapshot, held))
                    {
                        PlaylistIds = new[] { s.PlaylistId, s.PublishedPlaylistId }.OfType<Guid>().Distinct().ToList(),
                        Agenda = Schedules.ScheduleNow.Of(s, snapshot),
                        SceneName = snapshot.SceneOf(s.SceneId)?.Name,
                    };
                })
                .ToList()))
            .Where(g => g.Screens.Count > 0)
            .ToList();
        return new ScreenListing(groups) { HasPending = hasPending };
    }

    public async Task<ScreenDetails?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        if (await db.Screens.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id, cancellationToken).ConfigureAwait(false) is not { } screen
            || !access.Sees(snapshot.ZoneOf(screen)))
        {
            return null;
        }

        var contact = await db.Contacts.AsNoTracking().SingleOrDefaultAsync(c => c.ScreenId == id, cancellationToken).ConfigureAwait(false);
        var pairedBy = (await accounts.FindAsync([screen.PairedBy], cancellationToken).ConfigureAwait(false)).GetValueOrDefault(screen.PairedBy);
        var preview = Shown(screen, snapshot) is { } playlistId ? await PreviewAsync(playlistId, cancellationToken).ConfigureAwait(false) : null;
        return new ScreenDetails(
            screen.Id, screen.Name, snapshot.ZoneOf(screen), screen.PlaylistId, snapshot.PlaylistOf(screen.PlaylistId)?.Name,
            snapshot.StateOf(screen, contact), DeviceOf(contact), screen.PairedAt, pairedBy?.DisplayName ?? "",
            preview, screen.Shape, snapshot.IsPending(screen), screen.Version)
        {
            Preview = screen.PlaylistId is { } chosen ? await playlists.DraftAsync(chosen, cancellationToken).ConfigureAwait(false) : [],
            Shown = screen.PublishedPlaylistId is { } shown ? (await playlists.FindAsync(shown, cancellationToken).ConfigureAwait(false))?.Contents ?? [] : [],
            Today = Schedules.ScheduleNow.Today(screen, snapshot),
            Schedules = snapshot.AgendaOf(screen).Count,
            Agenda = Schedules.ScheduleNow.Of(screen, snapshot),
            Scene = snapshot.SceneOf(screen.SceneId) is { } scene ? await ScenePreviewAsync(scene, cancellationToken).ConfigureAwait(false) : null,
        };
    }

    /// <summary>What each part of the scene would show if published now.</summary>
    public async Task<Scenes.ScenePreview> ScenePreviewAsync(Scenes.Scene scene, CancellationToken cancellationToken = default)
    {
        return new Scenes.ScenePreview(scene.Id, scene.Name, scene.Layout, await previews.PartsAsync(scene, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>The playlist whose first picture stands for the screen: its own, or the first part of its scene.</summary>
    private static Guid? Shown(Screen screen, ScreenDirectory.Snapshot snapshot) =>
        screen.SceneId is not null ? snapshot.SceneOf(screen.SceneId)?.Part1 : screen.PlaylistId;

    /// <summary>« Rallumer »: the screen leaves its sleep for two hours at once, without « Publier » (rule 46).</summary>
    public async Task<ScreenOutcome> WakeAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        if (await db.Screens.SingleOrDefaultAsync(s => s.Id == id, cancellationToken).ConfigureAwait(false) is not { } screen
            || !access.Sees(snapshot.ZoneOf(screen)))
        {
            return ScreenOutcome.NotFound;
        }

        if (!snapshot.IsAsleep(screen))
        {
            return ScreenOutcome.Changed;
        }

        screen.AwakeUntil = snapshot.Now.Add(AwakeFor);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        signals.Notify(screen.Id, snapshot.RevisionOf(screen));
        return ScreenOutcome.Done;
    }

    /// <summary>
    /// Name, zone, playlist or scene, and format at once (rules 9, 15 and 16; scenes.md, rules 10 and 12). The zone counts at once; the rest
    /// reaches the device with « Publier » (rule 17). The turn of a landscape screen is kept for when it becomes portrait again.
    /// </summary>
    public async Task<ScreenOutcome> UpdateAsync(
        Guid id, uint version, string? name, Guid zoneId, ScreenShow show, ScreenShape shape, IReadOnlyList<ScreenWidget>? widgetsPosted = null,
        CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        if (await db.Screens.SingleOrDefaultAsync(s => s.Id == id, cancellationToken).ConfigureAwait(false) is not { } screen
            || !access.Sees(snapshot.ZoneOf(screen)))
        {
            return ScreenOutcome.NotFound;
        }

        if (screen.Version != version)
        {
            return ScreenOutcome.Changed;
        }

        if (Check(name, out var trimmed) is { } refused)
        {
            return refused;
        }

        if (!snapshot.Zones.Any(z => z.Id == zoneId) || !access.Sees(zoneId))
        {
            return ScreenOutcome.ZoneRefused;
        }

        if (show.Playlist is not null && snapshot.PlaylistOf(show.Playlist) is null)
        {
            return ScreenOutcome.PlaylistRefused;
        }

        if (show.Scene is not null && SceneRefusal(snapshot.SceneOf(show.Scene), shape) is { } sceneRefused)
        {
            return sceneRefused;
        }

        (screen.Name, screen.ZoneId, screen.Orientation) = (trimmed, zoneId, shape.Orientation);
        (screen.PlaylistId, screen.SceneId) = show.Scene is not null ? ((Guid?)null, show.Scene) : (show.Playlist, (Guid?)null);
        (screen.MirrorX, screen.MirrorY) = (shape.MirrorX, shape.MirrorY);
        if (shape.IsPortrait)
        {
            screen.Rotation = shape.Rotation;
        }

        if (widgetsPosted is not null
            && await widgets.PlaceAsync(screen.Id, widgetsPosted, cancellationToken).ConfigureAwait(false) is not WidgetOutcome.Done and var widgetRefused)
        {
            db.ChangeTracker.Clear();
            return WidgetOutcomes.Of(widgetRefused);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return ScreenOutcome.Changed;
        }

        return ScreenOutcome.Done;
    }

    /// <summary>
    /// A screen dropped on the title of a zone (interface.md, rule 29): only its zone changes, at once. Moved into a zone whose screens play in
    /// step, it becomes « À publier » by itself. Gives the zone it left.
    /// </summary>
    public async Task<(ScreenOutcome Outcome, Guid? From)> MoveZoneAsync(Guid id, Guid zoneId, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        if (await db.Screens.SingleOrDefaultAsync(s => s.Id == id, cancellationToken).ConfigureAwait(false) is not { } screen
            || !access.Sees(snapshot.ZoneOf(screen)))
        {
            return (ScreenOutcome.NotFound, null);
        }

        if (!snapshot.Zones.Any(z => z.Id == zoneId) || !access.Sees(zoneId))
        {
            return (ScreenOutcome.ZoneRefused, null);
        }

        var from = screen.ZoneId;
        screen.ZoneId = zoneId;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return (ScreenOutcome.Done, from);
    }

    /// <summary>The token is worth nothing from now on; a listening device is told at once (rule 10).</summary>
    public async Task<ScreenOutcome> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        if (await db.Screens.SingleOrDefaultAsync(s => s.Id == id, cancellationToken).ConfigureAwait(false) is not { } screen
            || !access.Sees(snapshot.ZoneOf(screen)))
        {
            return ScreenOutcome.NotFound;
        }

        db.Screens.Remove(screen);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        signals.Close(id);
        return ScreenOutcome.Done;
    }

    /// <summary>A scene must exist and be of the screen's format (rules 10 and 12).</summary>
    private static ScreenOutcome? SceneRefusal(Scenes.Scene? scene, ScreenShape shape) =>
        scene is null ? ScreenOutcome.SceneRefused
        : scene.Orientation != shape.Orientation ? ScreenOutcome.SceneFormat
        : null;

    public static ScreenOutcome? Check(string? name, out string trimmed)
    {
        trimmed = name?.Trim() ?? "";
        return trimmed.Length == 0 ? ScreenOutcome.NameMissing
            : trimmed.Length > Screen.NameMaxLength ? ScreenOutcome.NameTooLong
            : null;
    }

    /// <summary>The first image or video of the published playlist: the picture of the screen (decision 3).</summary>
    private async Task<Guid?> PreviewAsync(Guid playlistId, CancellationToken cancellationToken) =>
        (await playlists.FindAsync(playlistId, cancellationToken).ConfigureAwait(false))?.Contents.Select(c => c.MediaId).OfType<Guid>().Cast<Guid?>().FirstOrDefault();

    private static DeviceView DeviceOf(ScreenContact? contact) => new(contact?.LastSeenAt, contact?.PlayerType, contact?.PlayerVersion);
}
