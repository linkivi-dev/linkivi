using Linkivi.Media.Storage;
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
        services.AddScoped<MediaAccess>();
        services.AddScoped<MediaService>();
        services.AddScoped<Linkivi.Media.Contracts.IMediaLibrary, MediaLibrary>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints) => MediaEndpoints.Map(endpoints);
}
