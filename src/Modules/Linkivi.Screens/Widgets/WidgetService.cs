using Linkivi.Feeds.Contracts;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens.Widgets;

/// <summary>
/// The widgets (applications.md, rules 19 to 32): the owner and the administrators turn each kind on or off for the company; whoever
/// may change a screen adds and sets its widgets. What the screens show changes with « Publier » (ecrans.md, rule 50).
/// </summary>
internal sealed class WidgetService(ScreensDbContext db, ScreenAccess access, ScreenDirectory directory, IInstalledApplications applications, IFeeds feeds)
{
    public async Task<WidgetListing> ListAsync(CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var enabled = await EnabledAsync(cancellationToken).ConfigureAwait(false);
        var screens = await db.Screens.AsNoTracking().OrderBy(s => s.Name).Select(s => new { s.Id, s.Name }).ToListAsync(cancellationToken).ConfigureAwait(false);
        var on = await db.PlacedWidgets.AsNoTracking().Where(w => w.On).Select(w => new { w.Kind, w.ScreenId }).ToListAsync(cancellationToken).ConfigureAwait(false);
        var rows = (await OfferedAsync(cancellationToken).ConfigureAwait(false)).Select(kind => new WidgetRow(
            kind, enabled.Contains(kind), screens.Where(s => on.Any(w => w.Kind == kind && w.ScreenId == s.Id)).Select(s => s.Name).ToList())).ToList();
        return new WidgetListing(rows, screens.Count, access.CanManage);
    }

    /// <summary>
    /// The switch of Réglages > Widgets (rules 21 and 22): off, the kind leaves every screen and keeps its settings there. Turning off the last
    /// widget while Découpage d'écran is off would hide the scenes: refused while one carries a widget, whose names it returns (scenes.md, rule 17).
    /// </summary>
    public async Task<IReadOnlyList<string>> SwitchAsync(WidgetKind kind, bool on, CancellationToken cancellationToken = default)
    {
        access.DemandManage();
        if (!(await OfferedAsync(cancellationToken).ConfigureAwait(false)).Contains(kind))
        {
            return [];
        }

        var row = await db.EnabledWidgets.SingleOrDefaultAsync(e => e.Kind == kind, cancellationToken).ConfigureAwait(false);
        if (on && row is null)
        {
            db.EnabledWidgets.Add(new EnabledWidget { Kind = kind });
        }
        else if (!on && row is not null)
        {
            if (await ScenesNeedingAsync(kind, cancellationToken).ConfigureAwait(false) is { Count: > 0 } scenes)
            {
                return scenes;
            }

            db.EnabledWidgets.Remove(row);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return [];
    }

    /// <summary>The scenes that carry a widget, when <paramref name="kind"/> is the last one on and nothing else keeps Scènes visible.</summary>
    private async Task<IReadOnlyList<string>> ScenesNeedingAsync(WidgetKind kind, CancellationToken cancellationToken)
    {
        var enabled = await EnabledAsync(cancellationToken).ConfigureAwait(false);
        if (enabled.Any(k => k != kind))
        {
            return [];
        }

        foreach (var application in IInstalledApplications.NeedScenes)
        {
            if (await applications.IsOnAsync(application, cancellationToken).ConfigureAwait(false))
            {
                return [];
            }
        }

        var carrying = await db.PlacedWidgets.AsNoTracking().Where(w => w.SceneId != null && w.On && enabled.Contains(w.Kind))
            .Select(w => w.SceneId!.Value).Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);
        return await db.Scenes.AsNoTracking().Where(s => carrying.Contains(s.Id)).OrderBy(s => s.Name).Select(s => s.Name)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The widgets the window of a screen offers (ecrans.md, rule 49): every kind the company keeps on, as set there or by default.</summary>
    public Task<IReadOnlyList<ScreenWidget>> OfScreenAsync(Guid screenId, CancellationToken cancellationToken = default) =>
        OfAsync(WidgetHolder.Screen(screenId), cancellationToken);

    /// <summary>The widgets the window of a scene offers (scenes.md, rule 9), as for a screen.</summary>
    public Task<IReadOnlyList<ScreenWidget>> OfSceneAsync(Guid sceneId, CancellationToken cancellationToken = default) =>
        OfAsync(WidgetHolder.Scene(sceneId), cancellationToken);

    /// <summary>The widgets a new scene offers: each kind the company keeps on, off, as by default.</summary>
    public Task<IReadOnlyList<ScreenWidget>> OfNewSceneAsync(CancellationToken cancellationToken = default) =>
        OfAsync(WidgetHolder.Scene(Guid.Empty), cancellationToken);

    private async Task<IReadOnlyList<ScreenWidget>> OfAsync(WidgetHolder holder, CancellationToken cancellationToken)
    {
        var enabled = await EnabledAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.PlacedWidgets.AsNoTracking().Where(holder.Owns).ToListAsync(cancellationToken).ConfigureAwait(false);
        return enabled.Order().Select(kind => rows.FirstOrDefault(r => r.Kind == kind) is { } row ? WidgetRules.View(row) : WidgetRules.Default(kind)).ToList();
    }

    /// <summary>
    /// The widgets the window of a screen posted (rules 23 to 28), checked and kept with the rest of the window, which saves them. Those
    /// already on keep their place; one switched on takes the first free place for it. A widget off keeps its settings.
    /// </summary>
    public Task<WidgetOutcome> PlaceAsync(Guid screenId, IReadOnlyList<ScreenWidget> posted, CancellationToken cancellationToken = default) =>
        PlaceAsync(WidgetHolder.Screen(screenId), posted, cancellationToken);

    /// <summary>The widgets the window of a scene posted (scenes.md, rule 9), checked as for a screen and kept with the scene.</summary>
    public async Task<WidgetOutcome> PlaceAsync(WidgetHolder holder, IReadOnlyList<ScreenWidget> posted, CancellationToken cancellationToken = default)
    {
        var enabled = await EnabledAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.PlacedWidgets.Where(holder.Owns).ToListAsync(cancellationToken).ConfigureAwait(false);
        var wanted = posted.Where(p => enabled.Contains(p.Kind)).DistinctBy(p => p.Kind)
            .Select(p => p with { Settings = WidgetChecks.Kept(p.Kind, p.Settings) }).ToList();
        if (wanted.Select(WidgetChecks.Check).FirstOrDefault(o => o is not null) is { } refused)
        {
            return refused;
        }

        foreach (var feed in wanted.Where(w => w.On && w.Kind == WidgetKind.Rss))
        {
            if ((await feeds.CheckAsync(feed.Settings.Address, cancellationToken).ConfigureAwait(false)).Status is FeedStatus.NotAFeed or FeedStatus.Invalid)
            {
                return WidgetOutcome.NotAFeed;
            }
        }

        bool WasOn(WidgetKind kind) => rows.Any(r => r.Kind == kind && r.On);
        var taken = new HashSet<WidgetPlace>();
        var kept = new Dictionary<WidgetKind, WidgetPlace>();
        foreach (var widget in wanted.Where(w => w.On).OrderBy(w => WasOn(w.Kind) ? 0 : 1).ThenBy(w => w.Kind))
        {
            var place = !taken.Contains(widget.Place) ? widget.Place
                : WasOn(widget.Kind) ? null
                : WidgetRules.FirstFree(widget.Kind, widget.Place, taken);
            if (place is not { } free)
            {
                return WasOn(widget.Kind) ? WidgetOutcome.PlaceTaken : WidgetOutcome.NoRoom;
            }

            taken.Add(free);
            kept[widget.Kind] = free;
        }

        foreach (var widget in wanted)
        {
            var row = rows.FirstOrDefault(r => r.Kind == widget.Kind);
            if (row is null && !widget.On)
            {
                continue;
            }

            if (row is null)
            {
                row = new PlacedWidget { Id = Guid.CreateVersion7(), ScreenId = holder.ScreenId, SceneId = holder.SceneId, Kind = widget.Kind };
                db.PlacedWidgets.Add(row);
            }

            (row.On, row.Place, row.Size, row.Look, row.Settings) =
                (widget.On, kept.GetValueOrDefault(widget.Kind, widget.Place), widget.Size, widget.Look, widget.Settings);
        }

        return WidgetOutcome.Done;
    }

    /// <summary>The screens a widget of <paramref name="screenId"/> can be copied to: those the person may change (rules 29 and 31).</summary>
    public async Task<IReadOnlyList<CopyTarget>> CopyTargetsAsync(Guid screenId, WidgetKind kind, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var has = await db.PlacedWidgets.AsNoTracking().Where(w => w.Kind == kind && w.On && w.ScreenId != null).Select(w => w.ScreenId!.Value).ToListAsync(cancellationToken).ConfigureAwait(false);
        var screens = await db.Screens.AsNoTracking().Where(s => s.Id != screenId).OrderBy(s => s.Name).ToListAsync(cancellationToken).ConfigureAwait(false);
        return screens.Where(s => access.Sees(snapshot.ZoneOf(s)))
            .Select(s => new CopyTarget(s.Id, s.Name, snapshot.Zones.FirstOrDefault(z => z.Id == snapshot.ZoneOf(s))?.Name ?? "", has.Contains(s.Id))).ToList();
    }

    /// <summary>
    /// « Copier sur d'autres écrans » (rule 29): the widget, as set on <paramref name="screenId"/>, is added or replaced on each target. A
    /// target where another widget takes its place is left aside.
    /// </summary>
    public async Task<CopyResult> CopyAsync(Guid screenId, WidgetKind kind, IReadOnlyCollection<Guid> targets, CancellationToken cancellationToken = default)
    {
        var allowed = (await CopyTargetsAsync(screenId, kind, cancellationToken).ConfigureAwait(false)).Where(t => targets.Contains(t.Id)).ToList();
        var source = await db.PlacedWidgets.AsNoTracking().SingleOrDefaultAsync(w => w.ScreenId == screenId && w.Kind == kind && w.On, cancellationToken).ConfigureAwait(false);
        if (source is null || allowed.Count == 0)
        {
            return new CopyResult(WidgetOutcome.NotFound, 0, []);
        }

        var enabled = await EnabledAsync(cancellationToken).ConfigureAwait(false);
        var ids = allowed.Select(t => t.Id).ToList();
        var rows = await db.PlacedWidgets.Where(w => w.ScreenId != null && ids.Contains(w.ScreenId.Value)).ToListAsync(cancellationToken).ConfigureAwait(false);
        var skipped = new List<string>();
        foreach (var target in allowed)
        {
            if (rows.Any(r => r.ScreenId == target.Id && r.Kind != kind && r.On && enabled.Contains(r.Kind) && r.Place == source.Place))
            {
                skipped.Add(target.Name);
                continue;
            }

            var row = rows.FirstOrDefault(r => r.ScreenId == target.Id && r.Kind == kind);
            if (row is null)
            {
                row = new PlacedWidget { Id = Guid.CreateVersion7(), ScreenId = target.Id, Kind = kind };
                db.PlacedWidgets.Add(row);
            }

            (row.On, row.Place, row.Size, row.Look, row.Settings) = (true, source.Place, source.Size, source.Look, source.Settings);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new CopyResult(WidgetOutcome.Done, allowed.Count - skipped.Count, skipped);
    }

    /// <summary>The kinds the company keeps on, the feed only while Flux RSS is installed (rule 17 bis).</summary>
    private async Task<HashSet<WidgetKind>> EnabledAsync(CancellationToken cancellationToken) =>
        WidgetRules.Usable(
            await db.EnabledWidgets.AsNoTracking().Select(e => e.Kind).ToListAsync(cancellationToken).ConfigureAwait(false),
            await RssInstalledAsync(cancellationToken).ConfigureAwait(false));

    /// <summary>The kinds Réglages > Widgets lists: the feed is hidden while Flux RSS is not installed (rule 17 bis).</summary>
    private async Task<IReadOnlyList<WidgetKind>> OfferedAsync(CancellationToken cancellationToken)
    {
        var rss = await RssInstalledAsync(cancellationToken).ConfigureAwait(false);
        return Enum.GetValues<WidgetKind>().Where(k => k != WidgetKind.Rss || rss).ToList();
    }

    private Task<bool> RssInstalledAsync(CancellationToken cancellationToken) => applications.IsOnAsync(IInstalledApplications.Rss, cancellationToken);
}

/// <summary>What a widget is on: a screen or a scene (ADR 0027).</summary>
internal sealed record WidgetHolder(Guid? ScreenId, Guid? SceneId)
{
    public static WidgetHolder Screen(Guid id) => new(id, null);

    public static WidgetHolder Scene(Guid id) => new(null, id);

    public System.Linq.Expressions.Expression<Func<PlacedWidget, bool>> Owns
    {
        get
        {
            var (screen, scene) = (ScreenId, SceneId);
            return screen is not null ? w => w.ScreenId == screen : w => w.SceneId == scene;
        }
    }
}
