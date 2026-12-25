using Linkivi.Accounts.Contracts;
using Linkivi.Modularity;
using Linkivi.Playlists.Contracts;
using Linkivi.Screens.Player;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Linkivi.Screens;

public sealed class ScreensModule : IModule
{
    public const string PlayerDocument = "player-v1";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.Configure<PlayerOptions>(configuration.GetSection("Player"));
        services.AddModuleDbContext<ScreensDbContext>();
        services.AddSingleton<ScreenSignals>();
        services.AddSingleton<Remote.ScreenShots>();
        services.AddSingleton<Remote.RefreshProgress>();
        services.AddScoped<Remote.ScreenCommands>();
        services.AddScoped<Remote.ScreenRemote>();
        services.AddScoped<Remote.RemoteViews>();
        services.AddSingleton<Updates.OfferedPlayers>();
        services.AddScoped<Updates.UpdateQueue>();
        services.AddScoped<Updates.PlayerUpdates>();
        services.AddScoped<Updates.IPlayerUpdates>(provider => provider.GetRequiredService<Updates.PlayerUpdates>());
        services.AddSingleton<Updates.PlayerUpdater>();
        services.AddHostedService(provider => provider.GetRequiredService<Updates.PlayerUpdater>());
        services.AddSingleton<PlayerBuild>();
        services.AddScoped<Linkivi.Screens.Contracts.IScreenCensus, ScreenCensus>();
        services.AddScoped<Linkivi.Screens.Contracts.IScreenPulse, ScreenPulseReader>();
        services.AddSingleton<Linkivi.Screens.Contracts.IPlayerDownloads, Player.PlayerDownloadsReader>();
        services.AddScoped<Linkivi.Screens.Contracts.IScreenCount, ScreenCount>();
        services.AddSingleton<CodeAttempts>();
        services.AddScoped<ScreenAccess>();
        services.AddScoped<ScreenDirectory>();
        services.AddScoped<ScreenService>();
        services.AddScoped<ScreenConnection>();
        services.AddScoped<ScreenPublishing>();
        services.AddScoped<IScreenPublication>(provider => provider.GetRequiredService<ScreenPublishing>());
        services.AddScoped<ScreenScheduling>();
        services.AddScoped<Schedules.ScheduleService>();
        services.AddSingleton<ScheduledPublisher>();
        services.AddHostedService(provider => provider.GetRequiredService<ScheduledPublisher>());
        services.AddScoped<Widgets.WidgetService>();
        services.AddScoped<ScreenPlaylists>();
        services.AddScoped<Scenes.SceneService>();
        services.AddScoped<Scenes.ScenePreviews>();
        services.AddScoped<Scenes.SceneShapes>();
        services.AddScoped<ISceneCatalog, Scenes.SceneCatalog>();
        services.AddScoped<Linkivi.Media.Contracts.IMediaUsage, Scenes.SceneMediaUsage>();
        services.AddScoped<ICompositionUsage, Scenes.SceneCompositionUsage>();
        services.AddScoped<IScreenOverview, ScreenOverviewReader>();
        services.AddScoped<IPlaylistUsage>(provider => provider.GetRequiredService<ScreenPlaylists>());
        services.AddScoped<PlayerSession>();
        services.AddScoped<PairingService>();
        services.AddScoped<PlayerService>();
        services.AddScoped<IBlockedPages, BlockedPages>();
        services.AddScoped<PlayerWeatherService>();
        services.AddScoped<PlayerTableService>();
        services.AddOpenApi(PlayerDocument, options =>
        {
            options.ShouldInclude = description =>
                description.RelativePath?.StartsWith(PlayerEndpoints.Prefix[1..] + "/", StringComparison.Ordinal) == true;
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = "Linkivi player";
                document.Info.Version = "v1";
                document.Servers?.Clear();
                return Task.CompletedTask;
            });
        });
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        PlayerEndpoints.Map(endpoints);
        PlayerPage.Map(endpoints);
        AndroidApp.Map(endpoints);
        RaspberryPiPackage.Map(endpoints);
        Pages.ScreenLiveEndpoint.Map(endpoints);
        Pages.ScreenCodeEndpoint.Map(endpoints);
        Pages.Remote.ScreenShotEndpoint.Map(endpoints);
        Pages.Updates.UpdateTrayEndpoint.Map(endpoints);
        endpoints.MapOpenApi("/openapi/{documentName}.json").AllowAnonymous().WithMetadata(WithoutSignedInPerson.Instance);
    }
}
