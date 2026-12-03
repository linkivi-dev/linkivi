using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens.Widgets;

/// <summary>
/// The company's widgets (applications.md, rules 20 to 31): the owner and the administrators add, set, switch off and delete them;
/// everyone sees them. What the screens show changes with « Publier » (ecrans.md, rule 50).
/// </summary>
internal sealed class WidgetService(
    ScreensDbContext db, ScreenAccess access, ScreenDirectory directory, IPublishedPlaylists playlists, TimeProvider clock)
{
    public async Task<WidgetListing> ListAsync(CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var screens = await db.Screens.AsNoTracking().Select(s => new { s.Id, s.ZoneId }).ToListAsync(cancellationToken).ConfigureAwait(false);
        var rows = snapshot.Widgets.OrderBy(w => w.CreatedAt).Select(w => new WidgetRow(
            w.Id, w.Kind, w.Name, w.Settings, w.Place, w.On, w.AllScreens,
            snapshot.Zones.Where(z => w.ZoneIds.Contains(z.Id)).Select(z => z.Name).ToList(),
            screens.Count(s => w.Aims(snapshot.Zones.Any(z => z.Id == s.ZoneId) ? s.ZoneId : snapshot.Zones.FirstOrDefault(z => z.IsDefault)?.Id ?? s.ZoneId)))).ToList();
        return new WidgetListing(rows, screens.Count, access.CanManage);
    }

    /// <summary>What the window of a widget needs: the widget (null for a new one), the zones, the screens to preview and the other widgets.</summary>
    public async Task<WidgetWindow?> WindowAsync(Guid? id, CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var widget = id is { } wanted ? snapshot.Widgets.FirstOrDefault(w => w.Id == wanted) : null;
        if (id is not null && widget is null)
        {
            return null;
        }

        var screens = new List<WidgetScreen>();
        foreach (var screen in await db.Screens.AsNoTracking().OrderBy(s => s.Name).ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            var zone = snapshot.ZoneOf(screen);
            if (!access.Sees(zone))
            {
                continue;
            }

            var media = screen.PlaylistId is { } playlist
                ? (await playlists.FindAsync(playlist, cancellationToken).ConfigureAwait(false))?.Contents.Select(c => c.MediaId).OfType<Guid>().Cast<Guid?>().FirstOrDefault()
                : null;
            var others = snapshot.WidgetsOf(screen).Where(w => w.Id != widget?.Id).Select(WidgetRules.ToPlayer).ToList();
            screens.Add(new WidgetScreen(screen.Id, screen.Name, zone, screen.Shape.IsPortrait, media, snapshot.PlaylistOf(screen.PlaylistId)?.Name, others));
        }

        var takers = snapshot.Widgets.Where(w => w.On && w.Id != widget?.Id)
            .Select(w => new WidgetTaker(w.Name, w.Place, w.AllScreens, w.ZoneIds)).ToList();
        var view = widget is null ? null
            : new WidgetView(widget.Id, widget.Kind, widget.Name, widget.Place, widget.Size, widget.Look, widget.AllScreens, widget.ZoneIds, widget.Settings, widget.Version);
        return new WidgetWindow(view, snapshot.Zones, screens, takers);
    }

    /// <summary>Adds a widget (no <paramref name="id"/>) or sets one, checking every rule; nothing is kept when one is broken.</summary>
    public async Task<(WidgetOutcome Outcome, Guid Id)> SaveAsync(Guid? id, uint version, WidgetForm form, CancellationToken cancellationToken = default)
    {
        access.DemandManage();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        Widget? widget = null;
        if (id is { } wanted && (widget = await db.Widgets.SingleOrDefaultAsync(w => w.Id == wanted, cancellationToken).ConfigureAwait(false)) is null)
        {
            return (WidgetOutcome.NotFound, Guid.Empty);
        }

        if (widget is not null && widget.Version != version)
        {
            return (WidgetOutcome.Changed, widget.Id);
        }

        var kind = widget?.Kind ?? form.Kind;
        var zones = form.AllScreens ? [] : form.ZoneIds.Where(z => snapshot.Zones.Any(known => known.Id == z)).Distinct().ToList();
        if (WidgetChecks.Check(kind, form, zones) is { } refused)
        {
            return (refused, widget?.Id ?? Guid.Empty);
        }

        var target = new WidgetTaker("", form.Place, form.AllScreens, zones);
        if (snapshot.Widgets.Any(w => w.On && w.Id != widget?.Id && WidgetChecks.Clash(target, new WidgetTaker(w.Name, w.Place, w.AllScreens, w.ZoneIds))))
        {
            return (WidgetOutcome.PlaceTaken, widget?.Id ?? Guid.Empty);
        }

        if (widget is null)
        {
            widget = new Widget { Id = Guid.CreateVersion7(), Kind = kind, Name = "", CreatedAt = clock.GetUtcNow() };
            db.Widgets.Add(widget);
        }

        widget.Name = form.Name.Trim();
        (widget.Place, widget.Size, widget.Look, widget.AllScreens, widget.ZoneIds) = (form.Place, form.Size, form.Look, form.AllScreens, zones);
        widget.Settings = WidgetChecks.Kept(kind, form.Settings);
        return await SaveChangesAsync(cancellationToken).ConfigureAwait(false) ? (WidgetOutcome.Done, widget.Id) : (WidgetOutcome.Changed, widget.Id);
    }

    /// <summary>The switch of the list: off, the widget leaves every screen at the next « Publier », without being lost (rule 29).</summary>
    public async Task<WidgetOutcome> SwitchAsync(Guid id, bool on, CancellationToken cancellationToken = default)
    {
        access.DemandManage();
        if (await db.Widgets.SingleOrDefaultAsync(w => w.Id == id, cancellationToken).ConfigureAwait(false) is not { } widget)
        {
            return WidgetOutcome.NotFound;
        }

        if (on && !widget.On)
        {
            var target = new WidgetTaker(widget.Name, widget.Place, widget.AllScreens, widget.ZoneIds);
            var others = await db.Widgets.AsNoTracking().Where(w => w.On && w.Id != id).ToListAsync(cancellationToken).ConfigureAwait(false);
            if (others.Any(w => WidgetChecks.Clash(target, new WidgetTaker(w.Name, w.Place, w.AllScreens, w.ZoneIds))))
            {
                return WidgetOutcome.PlaceTaken;
            }
        }

        widget.On = on;
        return await SaveChangesAsync(cancellationToken).ConfigureAwait(false) ? WidgetOutcome.Done : WidgetOutcome.Changed;
    }

    public async Task<WidgetOutcome> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.DemandManage();
        if (await db.Widgets.SingleOrDefaultAsync(w => w.Id == id, cancellationToken).ConfigureAwait(false) is not { } widget)
        {
            return WidgetOutcome.NotFound;
        }

        db.Widgets.Remove(widget);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return WidgetOutcome.Done;
    }

    /// <summary>
    /// The switches of the window of a screen (ecrans.md, rule 49): of the widgets it showed, those left on lose their cut and the
    /// others are cut on this screen only. Saved with the rest of the window.
    /// </summary>
    public async Task CutAsync(Guid screenId, IReadOnlyCollection<Guid> shown, IReadOnlySet<Guid> kept, CancellationToken cancellationToken = default)
    {
        var known = await db.Widgets.AsNoTracking().Where(w => shown.Contains(w.Id)).Select(w => w.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
        var cuts = await db.WidgetCuts.Where(c => c.ScreenId == screenId).ToListAsync(cancellationToken).ConfigureAwait(false);
        db.WidgetCuts.RemoveRange(cuts.Where(c => kept.Contains(c.WidgetId)));
        db.WidgetCuts.AddRange(known.Where(w => !kept.Contains(w) && cuts.All(c => c.WidgetId != w)).Select(w => new WidgetCut { WidgetId = w, ScreenId = screenId }));
    }

    /// <summary>The widgets the window of a screen lists: those on and aimed at its zone, with whether they are cut there.</summary>
    public async Task<IReadOnlyList<ScreenWidget>> OfScreenAsync(Guid screenId, Guid zoneId, CancellationToken cancellationToken = default)
    {
        var widgets = await db.Widgets.AsNoTracking().Where(w => w.On).OrderBy(w => w.CreatedAt).ToListAsync(cancellationToken).ConfigureAwait(false);
        var cut = await db.WidgetCuts.AsNoTracking().Where(c => c.ScreenId == screenId).Select(c => c.WidgetId).ToListAsync(cancellationToken).ConfigureAwait(false);
        var zones = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        return widgets.Where(w => w.Aims(zoneId))
            .Select(w => new ScreenWidget(w.Id, w.Kind, w.Name, w.Place, w.AllScreens, zones.Zones.Where(z => w.ZoneIds.Contains(z.Id)).Select(z => z.Name).ToList(), !cut.Contains(w.Id), WidgetRules.ToPlayer(w)))
            .ToList();
    }

    private async Task<bool> SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }
}
