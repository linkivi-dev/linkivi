using Linkivi.Playlists.Contracts;

namespace Linkivi.Screens.Scenes;

/// <summary>
/// For the window of a scene (compositions.md, rules 2 ter and 2 quater): whether compositions can be made for its parts, and the
/// compositions of each part's playlist that have another shape than the part.
/// </summary>
internal sealed class SceneShapes(ICompositionShapes shapes, ICompositionCatalog compositions, IInstalledApplications applications)
{
    public Task<bool> CanComposeAsync(CancellationToken cancellationToken = default) => applications.IsOnAsync(PublishedContent.Composition, cancellationToken);

    public async Task<IReadOnlyList<IReadOnlyList<CompositionShape>>> OddAsync(
        ScreenOrientation orientation, SceneLayout layout, IReadOnlyList<Guid?> parts, IReadOnlyList<Guid?> fixedParts, CancellationToken cancellationToken = default)
    {
        var weights = SceneRules.Weights(layout);
        var library = fixedParts.Any(f => f is not null)
            ? (await compositions.ListAsync(cancellationToken).ConfigureAwait(false)).ToDictionary(c => c.Id)
            : [];
        var odd = new List<IReadOnlyList<CompositionShape>>();
        for (var index = 0; index < weights.Count; index++)
        {
            var (w, h) = SceneParts.Size(orientation == ScreenOrientation.Portrait, weights, index);
            if (index < fixedParts.Count && fixedParts[index] is { } shown)
            {
                odd.Add(library.TryGetValue(shown, out var page) && !SceneParts.SameShape(page.W, page.H, w, h) ? [new CompositionShape(page.Id, page.Name, page.W, page.H)] : []);
                continue;
            }

            odd.Add(index < parts.Count && parts[index] is { } playlist ? await shapes.OddAsync(playlist, w, h, cancellationToken).ConfigureAwait(false) : []);
        }

        return odd;
    }
}
