using Linkivi.Accounts;
using Linkivi.Canva;
using Linkivi.Feeds;
using Linkivi.Folders;
using Linkivi.Google;
using Linkivi.Immich;
using Linkivi.Integrations;
using Linkivi.Media;
using Linkivi.Modularity;
using Linkivi.Monitoring;
using Linkivi.Notifications;
using Linkivi.Organizations;
using Linkivi.Playlists;
using Linkivi.Screens;
using Linkivi.Weather;

namespace Linkivi.Host;

/// <summary>
/// The business modules loaded by the host. A new module is added here, and nowhere else.
/// </summary>
internal static class ModuleCatalog
{
    public static IReadOnlyList<IModule> All { get; } =
    [
        new NotificationsModule(),
        new FeedsModule(),
        new FoldersModule(),
        new WeatherModule(),
        new IntegrationsModule(),
        new CanvaModule(),
        new ImmichModule(),
        new GoogleModule(),
        new OrganizationsModule(),
        new MediaModule(),
        new PlaylistModule(),
        new ScreensModule(),
        new AccountsModule(),
        new MonitoringModule(),
    ];

    /// <summary>Assemblies whose pages the router serves, besides the host's own.</summary>
    public static System.Reflection.Assembly[] PageAssemblies { get; } =
        All.Select(m => m.GetType().Assembly).Distinct().ToArray();
}
