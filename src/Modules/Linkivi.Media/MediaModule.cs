using Linkivi.Media.Storage;
using Linkivi.Media.Videos;
using Linkivi.Modularity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Linkivi.Media;

public sealed class MediaModule : IModule
{
    private bool fakeStore;

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.Configure<MediaOptions>(configuration.GetSection("Media"));
        // The erasers run in this order: this one reads the rows that the module's own then deletes.
        services.AddScoped<Linkivi.Modularity.IOrganizationDataEraser, VideoSourcesEraser>();
        services.AddModuleDbContext<MediaDbContext>();
        services.AddSingleton<DiskMediaStorage>();
        services.AddSingleton<Storage.Objects.ObjectStoreHolder>();
        services.TryAddSingleton<IMediaStorage, RoutedMediaStorage>();
        services.AddSingleton<MediaMove>();
        services.AddHostedService(provider => provider.GetRequiredService<MediaMove>());
        services.AddScoped<Linkivi.Media.Contracts.IMediaStorageConsole, MediaStorageConsole>();
        switch (configuration.GetValue<string>("Media:ObjectStore") ?? "S3")
        {
            case "S3":
                services.AddHttpClient(Storage.Objects.S3ObjectStores.Client, client => client.Timeout = TimeSpan.FromSeconds(15));
                services.AddSingleton<Storage.Objects.IObjectStores, Storage.Objects.S3ObjectStores>();
                break;
            case "Fake":
                fakeStore = true;
                services.AddSingleton<Storage.Objects.FakeObjectStores>();
                services.AddSingleton<Storage.Objects.IObjectStores>(provider => provider.GetRequiredService<Storage.Objects.FakeObjectStores>());
                break;
            default:
                throw new InvalidOperationException("Media:ObjectStore is unknown: use 'S3' or 'Fake'.");
        }

        services.AddScoped<Linkivi.Modularity.IOrganizationDataEraser, MediaFilesEraser>();
        services.AddScoped<MediaAccess>();
        services.AddScoped<MediaService>();
        services.AddScoped<MediaRetouch>();
        services.AddScoped<MediaUses>();
        services.AddScoped<ImportRules>();
        services.AddScoped<Linkivi.Media.Contracts.IImportRules>(services => services.GetRequiredService<ImportRules>());
        services.AddSingleton<Linkivi.Media.Contracts.LibraryCopyRuns>();
        services.AddScoped<Linkivi.Media.Contracts.ILibraryCopies, LibraryCopies>();
        services.AddScoped<IMediaOverview, MediaOverviewReader>();
        services.AddScoped<Linkivi.Media.Contracts.IMediaSpace, MediaSpace>();
        services.AddScoped<Linkivi.Media.Contracts.IStoredFiles, StoredFiles>();
        switch (configuration.GetValue<string>("Media:Converter") ?? "Ffmpeg")
        {
            case "Ffmpeg":
                services.TryAddSingleton<IVideoConverter, FfmpegVideoConverter>();
                break;
            case "Fake":
                services.TryAddSingleton<IVideoConverter, FakeVideoConverter>();
                break;
            default:
                throw new InvalidOperationException("Media:Converter is unknown: use 'Ffmpeg' or 'Fake'.");
        }

        services.AddSingleton<VideoQueue>();
        services.AddScoped<VideoImporter>();
        services.AddSingleton<VideoFilm>();
        services.AddScoped<WorkFiles>();
        services.AddScoped<Linkivi.Media.Contracts.IVideoConversions, VideoConversions>();
        services.AddHostedService<VideoWorker>();
        services.AddHostedService<VideoWatch>();
        services.AddHostedService<VideoFilmCatchUp>();
        services.AddScoped<Linkivi.Media.Contracts.IMediaLibrary, MediaLibrary>();
        services.AddScoped<Linkivi.Media.Contracts.IAttachedMedia>(provider => provider.GetRequiredService<MediaService>());
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        MediaEndpoints.Map(endpoints);
        LibraryCopyEndpoints.Map(endpoints);
        if (fakeStore)
        {
            endpoints.ServiceProvider.GetRequiredService<Storage.Objects.FakeObjectStores>().Map(endpoints);
        }
    }
}
