using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Linkivi.Modularity.Tests;

public class ModuleHostTests
{
    [Fact]
    public void Each_module_adds_its_services_and_is_registered()
    {
        var services = new ServiceCollection();
        var module = new RecordingModule();

        services.AddModules(new ConfigurationBuilder().Build(), [module]);

        Assert.True(module.ServicesAdded);
        Assert.Same(module, services.BuildServiceProvider().GetRequiredService<IModule>());
    }

    private sealed class RecordingModule : IModule
    {
        public bool ServicesAdded { get; private set; }

        public void AddServices(IServiceCollection services, IConfiguration configuration) => ServicesAdded = true;

        public void MapEndpoints(IEndpointRouteBuilder endpoints)
        {
        }
    }
}
