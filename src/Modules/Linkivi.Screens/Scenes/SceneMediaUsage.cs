using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens.Scenes;

/// <summary>
/// A media a part of a scene shows all the time is in use (scenes.md, rule 7 bis; medias.md, rule 9): it cannot be deleted, the Médias page
/// names the scene, and a retouched image takes its place there, shown by the screens at the next « Publier ».
/// </summary>
internal sealed class SceneMediaUsage(ScreensDbContext db) : IMediaUsage
{
    public async Task<IReadOnlyList<string>> UsedByAsync(Guid mediaId, CancellationToken cancellationToken = default) =>
        (await ScenesAsync(cancellationToken).ConfigureAwait(false)).Where(s => s.Fixed.Contains(mediaId)).Select(s => s.Name).ToList();

    public async Task<IReadOnlyList<MediaUser>> UsersAsync(CancellationToken cancellationToken = default) =>
        (await ScenesAsync(cancellationToken).ConfigureAwait(false))
            .SelectMany(s => s.Fixed.OfType<Guid>().Distinct().Select(m => new MediaUser(m, s.Name, $"/scenes?open={s.Id}", 0)))
            .ToList();

    public async Task<IReadOnlyList<Guid>> UsedAsync(CancellationToken cancellationToken = default) =>
        (await ScenesAsync(cancellationToken).ConfigureAwait(false)).SelectMany(s => s.Fixed).OfType<Guid>().Distinct().ToList();

    public async Task ReplaceAsync(Guid replaced, Guid replacement, CancellationToken cancellationToken = default)
    {
        var scenes = await db.Scenes.Where(s => s.Fixed1 == replaced || s.Fixed2 == replaced || s.Fixed3 == replaced).ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var scene in scenes)
        {
            scene.Fixed1 = scene.Fixed1 == replaced ? replacement : scene.Fixed1;
            scene.Fixed2 = scene.Fixed2 == replaced ? replacement : scene.Fixed2;
            scene.Fixed3 = scene.Fixed3 == replaced ? replacement : scene.Fixed3;
        }

        if (scenes.Count > 0)
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<List<Scene>> ScenesAsync(CancellationToken cancellationToken) =>
        (await db.Scenes.AsNoTracking().Where(s => s.Fixed1 != null || s.Fixed2 != null || s.Fixed3 != null).ToListAsync(cancellationToken).ConfigureAwait(false))
            .Where(s => s.Fixed.Any(f => f is not null)).ToList();
}
