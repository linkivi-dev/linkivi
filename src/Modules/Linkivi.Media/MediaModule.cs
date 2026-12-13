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
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.Configure<MediaOptions>(configuration.GetSection("Media"));
        services.AddModuleDbContext<MediaDbContext>();
        services.TryAddSingleton<IMediaStorage, DiskMediaStorage>();
        services.AddScoped<Linkivi.Modularity.IOrganizationDataEraser, MediaFilesEraser>();
        services.AddScoped<MediaAccess>();
        services.AddScoped<MediaService>();
        services.AddScoped<MediaRetouch>();
        services.AddScoped<MediaUses>();
        services.AddScoped<IMediaOverview, MediaOverviewReader>();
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
        services.AddHostedService<VideoWorker>();
        services.AddHostedService<VideoFilmCatchUp>();
        services.AddScoped<Linkivi.Media.Contracts.IMediaLibrary, MediaLibrary>();
        services.AddScoped<Linkivi.Media.Contracts.IAttachedMedia>(provider => provider.GetRequiredService<MediaService>());
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints) => MediaEndpoints.Map(endpoints);
}
