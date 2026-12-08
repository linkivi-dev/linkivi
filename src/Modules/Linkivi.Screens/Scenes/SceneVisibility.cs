using Linkivi.Playlists.Contracts;
using Linkivi.Screens.Widgets;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens.Scenes;

/// <summary>Whether the Scènes menu shows (scenes.md, rule 1).</summary>
public interface ISceneVisibility
{
    /// <summary>True while the company keeps a widget on, or an application that needs the scenes.</summary>
    Task<bool> VisibleAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Scènes is neither an application nor a widget (rule 1): it shows while it serves, that is while a widget is on or an application that
/// needs it is (<see cref="IInstalledApplications.NeedScenes"/>); « Découpage d'écran » brings the split layouts (rule 5).
/// </summary>
internal sealed class SceneVisibility(ScreensDbContext db, IInstalledApplications applications) : ISceneVisibility
{
    public async Task<bool> VisibleAsync(CancellationToken cancellationToken = default)
    {
        foreach (var application in IInstalledApplications.NeedScenes)
        {
            if (await applications.IsOnAsync(application, cancellationToken).ConfigureAwait(false))
            {
                return true;
            }
        }

        return await WidgetsOnAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Whether the scenes may be split in 2 or 3 parts.</summary>
    public Task<bool> SplitAsync(CancellationToken cancellationToken = default) =>
        applications.IsOnAsync(IInstalledApplications.Split, cancellationToken);

    /// <summary>Whether the company keeps a widget on, the feed only while Flux RSS is installed.</summary>
    public async Task<bool> WidgetsOnAsync(CancellationToken cancellationToken = default) =>
        WidgetRules.Usable(
            await db.EnabledWidgets.AsNoTracking().Select(e => e.Kind).ToListAsync(cancellationToken).ConfigureAwait(false),
            await applications.IsOnAsync(IInstalledApplications.Rss, cancellationToken).ConfigureAwait(false)).Count > 0;
}
