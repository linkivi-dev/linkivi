using Linkivi.Media.Contracts;
using Linkivi.Playlists.Contracts;

namespace Linkivi.Screens.Scenes;

/// <summary>What each part of a scene would show if published now (rules 8 and 10): its playlist's draft, or its fixed media (rule 7 bis).</summary>
internal sealed class ScenePreviews(IPublishedPlaylists playlists, IMediaLibrary library)
{
    public async Task<IReadOnlyList<IReadOnlyList<PublishedContent>>> PartsAsync(Scene scene, CancellationToken cancellationToken = default)
    {
        var media = await library.FindAsync(scene.Fixed.OfType<Guid>(), cancellationToken).ConfigureAwait(false);
        var parts = new List<IReadOnlyList<PublishedContent>>();
        for (var index = 0; index < scene.Parts.Count; index++)
        {
            parts.Add(scene.Fixed[index] is { } fixedMedia
                ? media.TryGetValue(fixedMedia, out var found) ? [SceneRules.FixedContent(found)] : []
                : scene.Parts[index] is { } playlist ? await playlists.DraftAsync(playlist, cancellationToken).ConfigureAwait(false) : []);
        }

        return parts;
    }

    /// <summary>The name of what each part shows: its playlist's or its fixed media's; null for a part left black.</summary>
    public async Task<Dictionary<Guid, string>> MediaNamesAsync(IEnumerable<Scene> scenes, CancellationToken cancellationToken = default) =>
        (await library.FindAsync(scenes.SelectMany(s => s.Fixed).OfType<Guid>().Distinct(), cancellationToken).ConfigureAwait(false))
            .ToDictionary(m => m.Key, m => m.Value.Name);
}
