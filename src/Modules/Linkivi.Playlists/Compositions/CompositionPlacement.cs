using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists.Compositions;

/// <summary>Where a new composition made for a part of a scene goes (compositions.md, rules 2 ter and 2 quater).</summary>
public sealed record CompositionTarget(Guid? SceneId, int? Part, Guid? Replaces)
{
    /// <summary>The part shows the composition all the time, in place of what it showed (scenes.md, rule 7 bis).</summary>
    public bool Fixed { get; init; }
}

/// <summary>
/// After the first save of a composition made from a scene: an empty part plays a new list « {scene} · partie {n} » that holds it; a copy at
/// the format of a part takes the place of the original in its list only.
/// </summary>
internal sealed class CompositionPlacement(PlaylistsDbContext db, CompositionLibrary compositions, PlaylistService playlists, PlaylistChanges changes, SceneContents sceneContents, IEnumerable<ISceneCatalog> catalogs)
{
    /// <summary>Done after <paramref name="created"/> is saved, which joined <paramref name="playlistId"/> when given unless it replaces a composition there.</summary>
    public async Task PlaceAsync(Guid created, Guid? playlistId, CompositionTarget target, Func<string, int, string> listName, CancellationToken cancellationToken = default)
    {
        if (target is { Fixed: true, SceneId: { } fixedScene, Part: { } fixedPart })
        {
            foreach (var catalog in catalogs)
            {
                await catalog.PlaceFixedAsync(fixedScene, fixedPart, created, cancellationToken).ConfigureAwait(false);
            }

            return;
        }

        if (target.Replaces is { } original && playlistId is { } list)
        {
            await ReplaceAsync(list, original, created, cancellationToken).ConfigureAwait(false);
            return;
        }

        if (playlistId is not null || target is not { SceneId: { } sceneId, Part: { } part })
        {
            return;
        }

        var scene = (await sceneContents.ListAsync(cancellationToken).ConfigureAwait(false)).FirstOrDefault(s => s.Id == sceneId);
        if (scene is null || part < 0 || part >= scene.Parts || scene.PartPlaylists.ElementAtOrDefault(part) is not null)
        {
            return;
        }

        var name = listName(scene.Name, part + 1);
        var (outcome, made) = await playlists.CreateAsync(name.Length > Playlist.NameMaxLength ? name[..Playlist.NameMaxLength] : name, cancellationToken).ConfigureAwait(false);
        if (outcome != PlaylistOutcome.Done)
        {
            return;
        }

        await compositions.AddToPlaylistAsync(created, made, null, cancellationToken).ConfigureAwait(false);
        foreach (var catalog in catalogs)
        {
            await catalog.PlaceAsync(sceneId, part, made, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>The copy takes the place of the original in that list only (rule 2 quater).</summary>
    private async Task ReplaceAsync(Guid playlistId, Guid original, Guid copy, CancellationToken cancellationToken)
    {
        var version = await db.Playlists.AsNoTracking().Where(p => p.Id == playlistId).Select(p => (uint?)p.Version).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (version is null)
        {
            return;
        }

        await changes.ApplyAsync(playlistId, version.Value, (_, items) =>
        {
            foreach (var item in items.Where(i => Applications.CompositionOf(i.Application, i.Settings) == original))
            {
                item.Settings = Applications.Write(new CompositionSettings { CompositionId = copy });
            }

            return Task.FromResult(PlaylistOutcome.Done);
        }, cancellationToken: cancellationToken).ConfigureAwait(false);
    }
}
