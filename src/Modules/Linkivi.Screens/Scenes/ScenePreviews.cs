using Linkivi.Media.Contracts;
using Linkivi.Playlists.Contracts;

namespace Linkivi.Screens.Scenes;

/// <summary>
/// What each part of a scene would show if published now (rules 8 and 10): its playlist's draft, or its fixed media or composition (rule 7
/// bis).
/// </summary>
internal sealed class ScenePreviews(IPublishedPlaylists playlists, IMediaLibrary library, ICompositionCatalog compositions)
{
    public async Task<IReadOnlyList<IReadOnlyList<PublishedContent>>> PartsAsync(Scene scene, CancellationToken cancellationToken = default)
    {
        var media = await library.FindAsync(scene.Fixed.OfType<Guid>(), cancellationToken).ConfigureAwait(false);
        var pages = await compositions.ContentsAsync(scene.FixedMedia.Where(f => f is { Composition: true }).Select(f => f!.Id), SceneRules.FixedSeconds, cancellationToken)
            .ConfigureAwait(false);
        var parts = new List<IReadOnlyList<PublishedContent>>();
        for (var index = 0; index < scene.Parts.Count; index++)
        {
            parts.Add(scene.Fixed[index] is { } fixedMedia
                ? media.TryGetValue(fixedMedia, out var found) ? [SceneRules.FixedContent(found)] : pages.TryGetValue(fixedMedia, out var page) ? [page] : []
                : scene.Parts[index] is { } playlist ? await playlists.DraftAsync(playlist, cancellationToken).ConfigureAwait(false) : []);
        }

        return parts;
    }

    /// <summary>The name of what each fixed part shows: its media's or its composition's.</summary>
    public async Task<Dictionary<Guid, string>> MediaNamesAsync(IEnumerable<Scene> scenes, CancellationToken cancellationToken = default)
    {
        var all = scenes.ToList();
        var names = (await library.FindAsync(all.SelectMany(s => s.Fixed).OfType<Guid>().Distinct(), cancellationToken).ConfigureAwait(false))
            .ToDictionary(m => m.Key, m => m.Value.Name);
        if (all.Any(s => s.FixedMedia.Any(f => f is { Composition: true })))
        {
            foreach (var composition in await compositions.ListAsync(cancellationToken).ConfigureAwait(false))
            {
                names.TryAdd(composition.Id, composition.Name);
            }
        }

        return names;
    }
}
