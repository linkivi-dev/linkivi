using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Linkivi.Modularity;

/// <summary>
/// A business module plugged into the host. Each module lives in its own project
/// under <c>src/Modules</c> and exposes only its <c>.Contracts</c> project to other modules.
/// </summary>
public interface IModule
{
    void AddServices(IServiceCollection services, IConfiguration configuration);

    void MapEndpoints(IEndpointRouteBuilder endpoints);
}
