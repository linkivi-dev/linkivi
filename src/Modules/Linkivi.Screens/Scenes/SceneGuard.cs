using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens.Scenes;

/// <summary>Découpage d'écran may not be turned off while a scene is split in 2 or 3 parts: they are named (scenes.md, rule 17).</summary>
internal sealed class SceneGuard(ScreensDbContext db) : IApplicationGuard
{
    public async Task<IReadOnlyList<string>> NeedsAsync(string application, CancellationToken cancellationToken = default) =>
        application != IInstalledApplications.Split
            ? []
            : await db.Scenes.AsNoTracking().Where(s => s.Layout != SceneLayout.Full).OrderBy(s => s.Name).Select(s => s.Name)
                .ToListAsync(cancellationToken).ConfigureAwait(false);
}
