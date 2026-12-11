using Linkivi.Media.Contracts;
using Linkivi.Organizations.Contracts;
using Linkivi.Playlists.Contracts;
using Linkivi.Screens.Schedules;
using Linkivi.Screens.Widgets;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens.Scenes;

/// <summary>
/// The scenes of the company (scenes.md): list, read, create, change, delete. What the screens show changes with « Publier » (rule 14).
/// </summary>
internal sealed class SceneService(
    ScreensDbContext db, ScreenAccess access, ScreenDirectory directory, IPublishedPlaylists playlists, IMediaLibrary library, ScenePreviews previewer,
    WidgetService widgets, ICompositionCatalog compositions, IPlanLimits plans, TimeProvider clock)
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

        var media = previews ? await library.ListAsync(null, MediaShown, cancellationToken: cancellationToken).ConfigureAwait(false) : [];
        var offered = previews ? await compositions.ListAsync(cancellationToken).ConfigureAwait(false) : [];
        var pages = previews ? await compositions.ContentsAsync(offered.Select(c => c.Id), SceneRules.FixedSeconds, cancellationToken).ConfigureAwait(false)
            : new Dictionary<Guid, PublishedContent>();
        return new SceneOptions(snapshot.Playlists) { Previews = shown, Media = media, Compositions = offered, Pages = pages };
    }

    /// <summary>The most recent media a part may show all the time (rule 7 bis).</summary>
    private const int MediaShown = 200;

    /// <summary>The scenes by name (rule 3), with the screens that show them.</summary>
    public async Task<IReadOnlyList<SceneRow>> ListAsync(CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var screens = await db.Screens.AsNoTracking().Where(s => s.SceneId != null).OrderBy(s => s.Name)
            .Select(s => new { s.SceneId, s.Name }).ToListAsync(cancellationToken).ConfigureAwait(false);
        var media = await previewer.MediaNamesAsync(snapshot.Scenes, cancellationToken).ConfigureAwait(false);
        return snapshot.Scenes.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(s => s.CreatedAt)
            .Select(scene => new SceneRow(
                scene.Id, scene.Name, scene.Orientation, scene.Layout,
                scene.Parts.Select((p, i) => scene.Fixed[i] is { } m ? media.GetValueOrDefault(m) : snapshot.PlaylistOf(p)?.Name).ToList(),
                WidgetRules.OnScene(snapshot.Widgets, snapshot.Enabled, scene.Id).Count,
                screens.Where(s => s.SceneId == scene.Id).Select(s => s.Name).ToList()))
            .ToList();
    }

    /// <summary>The scenes a screen or a schedule may show, those of another format included: the page greys them (rule 10).</summary>
    public async Task<IReadOnlyList<SceneChoice>> ChoicesAsync(CancellationToken cancellationToken = default)
    {
        if (!access.CanView)
        {
            return [];
        }

        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        return snapshot.Scenes.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(s => ChoiceOf(s, snapshot)).ToList();
    }

    /// <summary>A scene as a chooser offers it, with the picture of each part (interface.md, rule 13).</summary>
    internal static SceneChoice ChoiceOf(Scene scene, ScreenDirectory.Snapshot snapshot) =>
        new(scene.Id, scene.Name, scene.Orientation, scene.Layout, scene.Parts.Select(p => snapshot.PlaylistOf(p)?.Name).OfType<string>().ToList())
        {
            Covers = scene.Parts.Zip(scene.FixedMedia, (part, media) => media is { Composition: false } ? media.Id : snapshot.PlaylistOf(part)?.Cover).ToList(),
        };

    public async Task<SceneDetails?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.DemandView();
        if (await db.Scenes.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id, cancellationToken).ConfigureAwait(false) is not { } scene)
        {
            return null;
        }

        var previews = await previewer.PartsAsync(scene, cancellationToken).ConfigureAwait(false);
        var use = await UseAsync(id, cancellationToken).ConfigureAwait(false);
        return new SceneDetails(scene.Id, scene.Name, scene.Orientation, scene.Layout, scene.Parts, scene.Version)
        {
            Fixed = scene.Fixed,
            Previews = previews,
            Screens = use.Users,
            Schedules = use.Schedules,
        };
    }

    /// <summary>How many scenes there are: a new one is offered « Scène {count + 1} » (rule 4).</summary>
    public Task<int> CountAsync(CancellationToken cancellationToken = default) => db.Scenes.CountAsync(cancellationToken);

    /// <summary>
    /// Creates (<paramref name="id"/> null) or changes a scene with its widgets (rules 4 to 9). A part plays a
    /// playlist without scene or a fixed media (rules 7 bis and 7 ter); the format of a scene shown or programmed stays (rule 12).
    /// </summary>
    public async Task<SceneResult> SaveAsync(
        Guid? id, uint version, SceneDraft draft, IReadOnlyList<ScreenWidget>? widgetsPosted, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        if (!(await plans.CurrentAsync(cancellationToken).ConfigureAwait(false)).Scenes)
        {
            return new(ScreenOutcome.PlanScenes);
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
        scene.SetParts(draft.Parts, draft.Fixed);
        var media = await library.FindAsync(scene.Fixed.OfType<Guid>(), cancellationToken).ConfigureAwait(false);
        var pages = (await compositions.ListAsync(cancellationToken).ConfigureAwait(false)).Select(c => c.Id).ToHashSet();
        scene.SetKinds(id => media.TryGetValue(id, out var found) && found.Type == MediaType.Video, id => !media.ContainsKey(id) && pages.Contains(id));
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

    /// <summary>
    /// « Dupliquer » (rule 4 bis): a new scene « {name} (copie) » of the same format, layout, playlists, fixed media and widgets, shown by no
    /// screen and programmed nowhere; null when the scene is gone or scenes are not in the offer (facturation.md, rule 3).
    /// </summary>
    public async Task<Guid?> DuplicateAsync(Guid id, Func<string, string> copyName, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        if (!(await plans.CurrentAsync(cancellationToken).ConfigureAwait(false)).Scenes
            || await db.Scenes.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id, cancellationToken).ConfigureAwait(false) is not { } source)
        {
            return null;
        }

        var name = copyName(source.Name);
        var copy = new Scene
        {
            Id = Guid.CreateVersion7(),
            Name = name.Length > Scene.NameMaxLength ? name[..Scene.NameMaxLength] : name,
            Orientation = source.Orientation,
            Layout = source.Layout,
            CreatedAt = clock.GetUtcNow(),
        };
        copy.SetParts(source.Parts, source.Fixed);
        (copy.FixedVideo1, copy.FixedVideo2, copy.FixedVideo3) = (source.FixedVideo1, source.FixedVideo2, source.FixedVideo3);
        (copy.FixedComposition1, copy.FixedComposition2, copy.FixedComposition3) = (source.FixedComposition1, source.FixedComposition2, source.FixedComposition3);
        db.Scenes.Add(copy);
        var placed = await db.PlacedWidgets.AsNoTracking().Where(w => w.SceneId == id).ToListAsync(cancellationToken).ConfigureAwait(false);
        db.PlacedWidgets.AddRange(placed.Select(w => new PlacedWidget
        {
            Id = Guid.CreateVersion7(),
            SceneId = copy.Id,
            Kind = w.Kind,
            On = w.On,
            Place = w.Place,
            Size = w.Size,
            Look = w.Look,
            Settings = w.Settings,
        }));
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return copy.Id;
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
        var lists = (await playlists.ListAsync(cancellationToken).ConfigureAwait(false)).Where(p => p.Scenes.Contains(id)).Select(p => p.Name).ToList();
        if (use.Users.Count > 0 || use.Schedules > 0 || lists.Count > 0)
        {
            return use with { Users = [.. use.Users, .. lists] };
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

        var known = (await playlists.ListAsync(cancellationToken).ConfigureAwait(false)).ToDictionary(p => p.Id);
        var chosen = draft.Parts.Take(SceneRules.PartsOf(draft.Layout)).Select((p, i) => i < draft.Fixed.Count && draft.Fixed[i] is not null ? null : p).OfType<Guid>().ToList();
        if (chosen.Any(p => !known.ContainsKey(p)))
        {
            return new(ScreenOutcome.PlaylistRefused);
        }

        if (chosen.FirstOrDefault(p => known[p].Scenes.Count > 0) is var looping && looping != Guid.Empty)
        {
            return new(ScreenOutcome.SceneLoop) { Users = [known[looping].Name] };
        }

        var media = draft.Fixed.Take(SceneRules.PartsOf(draft.Layout)).OfType<Guid>().Distinct().ToList();
        if (media.Count > 0)
        {
            var ready = (await library.FindAsync(media, cancellationToken).ConfigureAwait(false)).Values.Where(m => m.Ready).Select(m => m.Id);
            var pages = (await compositions.ListAsync(cancellationToken).ConfigureAwait(false)).Select(c => c.Id);
            if (media.Except(ready).Except(pages).Any())
            {
                return new(ScreenOutcome.PlaylistRefused);
            }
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
