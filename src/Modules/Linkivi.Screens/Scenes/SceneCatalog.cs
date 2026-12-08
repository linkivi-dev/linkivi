using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens.Scenes;

/// <summary>The scenes a playlist may play as contents (scenes.md, rule 18), with the playlists of their parts (rule 7 ter).</summary>
internal sealed class SceneCatalog(ScreensDbContext db) : ISceneCatalog
{
    public async Task<IReadOnlyList<SceneSummary>> ListAsync(CancellationToken cancellationToken = default) =>
        (await db.Scenes.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false))
            .OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(s => new SceneSummary(s.Id, s.Name, s.Orientation == ScreenOrientation.Portrait, s.Parts.Count, s.Parts.OfType<Guid>().ToList())
            {
                Weights = SceneRules.Weights(s.Layout),
            })
            .ToList();
}
