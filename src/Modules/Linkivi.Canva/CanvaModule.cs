using Linkivi.Canva.Contracts;
using Linkivi.Modularity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Linkivi.Canva;

/// <summary>The Canva account of each company (ADR 0034). Other modules reach it through <see cref="ICanvaAccount"/>.</summary>
public sealed class CanvaModule : IModule
{
    private bool fake;

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(CanvaOptions.Section);
        services.Configure<CanvaOptions>(section);
        services.TryAddSingleton(TimeProvider.System);
        services.AddModuleDbContext<CanvaDbContext>();
        services.AddSingleton<CanvaConnection>();
        services.AddScoped<CanvaAccountService>();
        services.AddScoped<ICanvaAccount>(sp => sp.GetRequiredService<CanvaAccountService>());
        switch (section.GetValue<string>(nameof(CanvaOptions.Source)) ?? "Web")
        {
            case "Web":
                services.AddSingleton<ICanvaProvider, WebCanvaProvider>();
                break;
            case "Fake":
                fake = true;
                services.AddSingleton<FakeCanvaProvider>();
                services.AddSingleton<ICanvaProvider>(sp => sp.GetRequiredService<FakeCanvaProvider>());
                break;
            case var other:
                throw new InvalidOperationException($"Canva:Source '{other}' is unknown: use 'Web' or 'Fake'.");
        }
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints) => CanvaEndpoints.Map(endpoints, fake);
}
