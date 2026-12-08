using Linkivi.Playlists.Contracts;
using Linkivi.Screens.Schedules;
using Linkivi.Screens.Widgets;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens.Scenes;

/// <summary>
/// The scenes of the company (scenes.md): list, read, create, change, delete. What the screens show changes with « Publier » (rule 14).
/// </summary>
internal sealed class SceneService(
    ScreensDbContext db, ScreenAccess access, ScreenDirectory directory, SceneVisibility visibility, IPublishedPlaylists playlists,
    WidgetService widgets, TimeProvider clock)
{
    public async Task<SceneOptions> OptionsAsync(bool previews = false, CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var shown = new Dictionary<Guid, IReadOnlyList<PublishedContent>>();
        foreach (var playlist in previews ? snapshot.Playlists : [])
        {
            shown[playlist.Id] = await playlists.DraftAsync(playlist.Id, cancellationToken).ConfigureAwait(false);
        }

        return new SceneOptions(await visibility.SplitAsync(cancellationToken).ConfigureAwait(false), snapshot.Playlists) { Previews = shown };
    }

    /// <summary>The scenes by name (rule 3), with the screens that show them.</summary>
    public async Task<IReadOnlyList<SceneRow>> ListAsync(CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var screens = await db.Screens.AsNoTracking().Where(s => s.SceneId != null).OrderBy(s => s.Name)
            .Select(s => new { s.SceneId, s.Name }).ToListAsync(cancellationToken).ConfigureAwait(false);
        return snapshot.Scenes.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(s => s.CreatedAt)
            .Select(scene => new SceneRow(
                scene.Id, scene.Name, scene.Orientation, scene.Layout, scene.Parts.Select(p => snapshot.PlaylistOf(p)?.Name).ToList(),
                WidgetRules.OnScene(snapshot.Widgets, snapshot.Enabled, scene.Id).Count,
                screens.Where(s => s.SceneId == scene.Id).Select(s => s.Name).ToList()))
            .ToList();
    }

    /// <summary>The scenes a screen or a schedule may show, those of another format included: the page greys them (rule 10).</summary>
    public async Task<IReadOnlyList<SceneChoice>> ChoicesAsync(CancellationToken cancellationToken = default)
    {
        if (!access.CanView || !await visibility.VisibleAsync(cancellationToken).ConfigureAwait(false))
        {
            return [];
        }

        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        return snapshot.Scenes.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(s => new SceneChoice(s.Id, s.Name, s.Orientation, s.Layout, s.Parts.Select(p => snapshot.PlaylistOf(p)?.Name).OfType<string>().ToList()))
            .ToList();
    }

    public async Task<SceneDetails?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.DemandView();
        if (await db.Scenes.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id, cancellationToken).ConfigureAwait(false) is not { } scene)
        {
            return null;
        }

        var previews = new List<IReadOnlyList<PublishedContent>>();
        foreach (var part in scene.Parts)
        {
            previews.Add(part is { } playlist ? await playlists.DraftAsync(playlist, cancellationToken).ConfigureAwait(false) : []);
        }

        var use = await UseAsync(id, cancellationToken).ConfigureAwait(false);
        return new SceneDetails(scene.Id, scene.Name, scene.Orientation, scene.Layout, scene.Parts, scene.Version)
        {
            Previews = previews, Screens = use.Users, Schedules = use.Schedules,
        };
    }

    /// <summary>How many scenes there are: a new one is offered « Scène {count + 1} » (rule 4).</summary>
    public Task<int> CountAsync(CancellationToken cancellationToken = default) => db.Scenes.CountAsync(cancellationToken);

    /// <summary>
    /// Creates (<paramref name="id"/> null) or changes a scene with its widgets (rules 4 to 9). A split layout needs Découpage d'écran unless
    /// the scene had it already; the format of a scene shown or programmed stays (rule 12).
    /// </summary>
    public async Task<SceneResult> SaveAsync(
        Guid? id, uint version, SceneDraft draft, IReadOnlyList<ScreenWidget>? widgetsPosted, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        if (!await visibility.VisibleAsync(cancellationToken).ConfigureAwait(false))
        {
            return new(ScreenOutcome.SceneRefused);
        }

        Scene? scene = null;
        if (id is { } existing)
        {
            scene = await db.Scenes.SingleOrDefaultAsync(s => s.Id == existing, cancellationToken).ConfigureAwait(false);
            if (scene is null)
            {
                return new(ScreenOutcome.NotFound);
            }

            if (scene.Version != version)
            {
                return new(ScreenOutcome.Changed);
            }
        }

        if (await RefusalAsync(scene, draft, cancellationToken).ConfigureAwait(false) is { } refused)
        {
            return refused;
        }

        if (scene is null)
        {
            scene = new Scene { Id = Guid.CreateVersion7(), Name = "", CreatedAt = clock.GetUtcNow() };
            db.Scenes.Add(scene);
        }

        (scene.Name, scene.Orientation, scene.Layout) = (draft.Name!.Trim(), draft.Orientation, draft.Layout);
        scene.SetParts(draft.Parts);
        if (widgetsPosted is not null
            && await widgets.PlaceAsync(WidgetHolder.Scene(scene.Id), widgetsPosted, cancellationToken).ConfigureAwait(false) is not WidgetOutcome.Done and var widgetRefused)
        {
            db.ChangeTracker.Clear();
            return new(WidgetOutcomes.Of(widgetRefused));
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return new(ScreenOutcome.Changed);
        }

        return new(ScreenOutcome.Done, scene.Id);
    }

    /// <summary>Refused while a screen shows it or a schedule programs it, naming them (rule 16); its widgets go with it.</summary>
    public async Task<SceneResult> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        if (await db.Scenes.SingleOrDefaultAsync(s => s.Id == id, cancellationToken).ConfigureAwait(false) is not { } scene)
        {
            return new(ScreenOutcome.NotFound);
        }

        var use = await UseAsync(id, cancellationToken).ConfigureAwait(false);
        if (use.Users.Count > 0 || use.Schedules > 0)
        {
            return use;
        }

        db.Scenes.Remove(scene);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new(ScreenOutcome.Done, id);
    }

    private async Task<SceneResult?> RefusalAsync(Scene? scene, SceneDraft draft, CancellationToken cancellationToken)
    {
        var name = draft.Name?.Trim() ?? "";
        if (name.Length == 0 || name.Length > Scene.NameMaxLength)
        {
            return new(name.Length == 0 ? ScreenOutcome.NameMissing : ScreenOutcome.NameTooLong);
        }

        if (!Enum.IsDefined(draft.Layout) || !Enum.IsDefined(draft.Orientation))
        {
            return new(ScreenOutcome.LayoutRefused);
        }

        if (draft.Layout != SceneLayout.Full && scene?.Layout != draft.Layout && !await visibility.SplitAsync(cancellationToken).ConfigureAwait(false))
        {
            return new(ScreenOutcome.LayoutRefused);
        }

        var known = (await playlists.ListAsync(cancellationToken).ConfigureAwait(false)).Select(p => p.Id).ToHashSet();
        if (draft.Parts.Take(SceneRules.PartsOf(draft.Layout)).Any(p => p is { } playlist && !known.Contains(playlist)))
        {
            return new(ScreenOutcome.PlaylistRefused);
        }

        if (scene is not null && scene.Orientation != draft.Orientation
            && await UseAsync(scene.Id, cancellationToken).ConfigureAwait(false) is { } use && (use.Users.Count > 0 || use.Schedules > 0))
        {
            return use with { Outcome = ScreenOutcome.SceneFormat };
        }

        return null;
    }

    private async Task<SceneResult> UseAsync(Guid id, CancellationToken cancellationToken)
    {
        var screens = await db.Screens.AsNoTracking().Where(s => s.SceneId == id).OrderBy(s => s.Name).Select(s => s.Name)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var schedules = await db.Schedules.AsNoTracking().CountAsync(s => s.Kind == ScheduleKind.Scene && s.SceneId == id, cancellationToken).ConfigureAwait(false);
        return new(ScreenOutcome.InUse) { Users = screens, Schedules = schedules };
    }
}
