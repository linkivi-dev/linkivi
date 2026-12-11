using Linkivi.Folders.Contracts;
using Linkivi.Modularity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Linkivi.Folders;

/// <summary>Folders of Médias, Compositions, Listes and Scènes (ADR 0032). Pages reach them through <see cref="IFolders"/>.</summary>
public sealed class FoldersModule : IModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddModuleDbContext<FoldersDbContext>();
        services.AddScoped<IFolders, FolderService>();
        services.AddScoped<FolderLabels>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
    }
}
