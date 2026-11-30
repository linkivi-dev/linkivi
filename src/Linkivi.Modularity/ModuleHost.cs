using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Linkivi.Modularity;

public static class ModuleHost
{
    public static IServiceCollection AddModules(
        this IServiceCollection services, IConfiguration configuration, IEnumerable<IModule> modules)
    {
        ArgumentNullException.ThrowIfNull(modules);
        services.AddScoped<CurrentOrganization>();
        services.AddScoped<ICurrentOrganization>(provider => provider.GetRequiredService<CurrentOrganization>());
        foreach (var module in modules)
        {
            module.AddServices(services, configuration);
            services.AddSingleton(module);
        }

        return services;
    }

    public static IEndpointRouteBuilder MapModules(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        foreach (var module in endpoints.ServiceProvider.GetServices<IModule>())
        {
            module.MapEndpoints(endpoints);
        }

        return endpoints;
    }
}
