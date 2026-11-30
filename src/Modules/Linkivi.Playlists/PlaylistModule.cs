using Linkivi.Media.Contracts;
using Linkivi.Modularity;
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
        services.AddScoped<IMediaUsage, PlaylistMediaUsage>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
    }
}
