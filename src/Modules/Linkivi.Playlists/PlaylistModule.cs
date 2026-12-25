using Linkivi.Media.Contracts;
using Linkivi.Modularity;
using Linkivi.Playlists.Contracts;
using Linkivi.Playlists.Picked;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Linkivi.Playlists;

public sealed class PlaylistModule : IModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddModuleDbContext<PlaylistsDbContext>();
        services.AddScoped<PlaylistAccess>();
        services.AddScoped<PlaylistChanges>();
        services.AddScoped<PlaylistService>();
        services.AddScoped<PlaylistEditor>();
        services.AddScoped<SlideshowEditor>();
        services.AddScoped<RssEditor>();
        services.AddScoped<WeatherEditor>();
        services.AddScoped<CanvaEditor>();
        services.AddScoped<ContentUses>();
        services.AddScoped<IPreparingContents, PreparingContents>();
        services.AddScoped<Linkivi.Canva.Contracts.ICanvaExportListener, CanvaJoin>();
        services.AddScoped<Linkivi.Canva.Contracts.ICanvaFollower, CanvaFollow>();
        services.AddScoped<GooglePagesEditor>();
        services.AddScoped<GoogleDriveEditor>();
        services.AddScoped<GoogleSheetsEditor>();
        services.AddScoped<Linkivi.Google.Contracts.IGoogleCopyListener, GoogleJoin>();
        services.AddScoped<Linkivi.Google.Contracts.IGoogleFollower, GoogleFollow>();
        services.AddScoped<Linkivi.Google.Contracts.IGoogleCopyListener, GoogleDriveJoin>();
        services.AddScoped<Linkivi.Google.Contracts.IGoogleFollower, GoogleDriveFollow>();
        services.AddScoped<ImmichEditor>();
        services.AddScoped<Linkivi.Immich.Contracts.IImmichCopyListener, ImmichJoin>();
        services.AddScoped<Linkivi.Immich.Contracts.IImmichFollower, ImmichFollow>();
        services.AddScoped<PickedFiles>();
        services.AddScoped<PickedDrafts>();
        services.AddScoped<PickedCopies>();
        services.AddScoped<Linkivi.Canva.Contracts.ICanvaFollower, PickedFollow>();
        services.AddScoped<Linkivi.Google.Contracts.IGoogleFollower, PickedFollow>();
        services.AddHostedService<PickedFilesWorker>();
        services.AddScoped<ApplicationSettings>();
        services.AddScoped<Compositions.CompositionService>();
        services.AddScoped<Compositions.CompositionUses>();
        services.AddScoped<Compositions.CompositionLibrary>();
        services.AddScoped<Compositions.CompositionPlacement>();
        services.AddScoped<ICompositionShapes, Compositions.CompositionShapes>();
        services.AddScoped<ICompositionCatalog, Compositions.CompositionCatalog>();
        services.AddScoped<HtmlPages.HtmlPageStore>();
        services.AddScoped<HtmlPages.HtmlPageLibrary>();
        services.AddScoped<HtmlPages.HtmlPageContents>();
        services.AddScoped<IHtmlDocuments>(provider => provider.GetRequiredService<HtmlPages.HtmlPageStore>());
        services.AddScoped<IStoredSpace, HtmlPages.HtmlPageSpace>();
        services.AddScoped<IPlaylistOverview, PlaylistOverviewReader>();
        services.AddScoped<IMediaUsage, PlaylistMediaUsage>();
        services.AddScoped<IMediaUsage, Compositions.CompositionMediaUsage>();
        services.AddScoped<PublishedPlaylists>();
        services.AddScoped<IPublishedPlaylists>(provider => provider.GetRequiredService<PublishedPlaylists>());
        services.AddScoped<SceneContents>();
        services.AddScoped<IInstalledApplications>(provider => provider.GetRequiredService<ApplicationSettings>());
        services.AddScoped<IApplicationCensus, ApplicationCensus>();
        services.AddScoped<IPlaylistPublisher>(provider => provider.GetRequiredService<PublishedPlaylists>());
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        Compositions.CompositionEndpoints.Map(endpoints);
        PickedEndpoints.Map(endpoints);
        HtmlPages.HtmlPageEndpoints.Map(endpoints);
    }
}
