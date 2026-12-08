using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens.Scenes;

/// <summary>
/// The scenes a playlist may play as contents (scenes.md, rule 18), with the playlists of their parts (rule 7 ter); a new composition made
/// for an empty part goes there (compositions.md, rule 2 ter).
/// </summary>
internal sealed class SceneCatalog(ScreensDbContext db, ScreenAccess access) : ISceneCatalog
{
    public async Task<IReadOnlyList<SceneSummary>> ListAsync(CancellationToken cancellationToken = default) =>
        (await db.Scenes.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false))
            .OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(s => new SceneSummary(s.Id, s.Name, s.Orientation == ScreenOrientation.Portrait, s.Parts.Count, s.Parts.OfType<Guid>().ToList())
            {
                Weights = SceneRules.Weights(s.Layout),
                PartPlaylists = s.Parts,
            })
            .ToList();

    public async Task<bool> PlaceAsync(Guid sceneId, int part, Guid playlistId, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        var scene = await db.Scenes.SingleOrDefaultAsync(s => s.Id == sceneId, cancellationToken).ConfigureAwait(false);
        if (scene is null || part < 0 || part >= scene.Parts.Count || scene.Parts[part] is not null || scene.Fixed[part] is not null)
        {
            return false;
        }

        var parts = scene.Parts.ToArray();
        parts[part] = playlistId;
        scene.SetParts(parts, scene.Fixed);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    public async Task<bool> PlaceFixedAsync(Guid sceneId, int part, Guid compositionId, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        var scene = await db.Scenes.SingleOrDefaultAsync(s => s.Id == sceneId, cancellationToken).ConfigureAwait(false);
        if (scene is null || part < 0 || part >= scene.Parts.Count)
        {
            return false;
        }

        var parts = scene.Parts.ToArray();
        var media = scene.Fixed.ToArray();
        var kinds = scene.FixedMedia.ToArray();
        (parts[part], media[part]) = (null, compositionId);
        scene.SetParts(parts, media);
        scene.SetKinds(id => kinds.Any(k => k is { Video: true } && k.Id == id), id => id == compositionId || kinds.Any(k => k is { Composition: true } && k.Id == id));
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }
}
