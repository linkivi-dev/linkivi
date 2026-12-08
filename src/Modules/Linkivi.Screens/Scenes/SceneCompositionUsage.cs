using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens.Scenes;

/// <summary>A composition a fixed part of a scene shows is in use (scenes.md, rule 7 bis): the Compositions page refuses to delete it and names the scene.</summary>
internal sealed class SceneCompositionUsage(ScreensDbContext db) : ICompositionUsage
{
    public async Task<IReadOnlyList<string>> ScenesAsync(Guid compositionId, CancellationToken cancellationToken = default) =>
        (await db.Scenes.AsNoTracking()
            .Where(s => (s.Fixed1 == compositionId && s.FixedComposition1) || (s.Fixed2 == compositionId && s.FixedComposition2) || (s.Fixed3 == compositionId && s.FixedComposition3))
            .ToListAsync(cancellationToken).ConfigureAwait(false))
            .Where(s => s.FixedMedia.Any(f => f is { Composition: true } && f.Id == compositionId))
            .Select(s => s.Name)
            .Order(StringComparer.CurrentCultureIgnoreCase)
            .ToList();
}
