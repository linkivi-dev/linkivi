using Linkivi.Canva.Contracts;
using Linkivi.Modularity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Linkivi.Canva;

/// <summary>The Canva account of each company (ADR 0034) and the exports of its designs (ADR 0036). Other modules reach them through <see cref="ICanvaAccount"/> and <see cref="ICanvaDesigns"/>.</summary>
public sealed class CanvaModule : IModule
{
    private bool fake;

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(CanvaOptions.Section);
        services.Configure<CanvaOptions>(section);
        services.TryAddSingleton(TimeProvider.System);
        services.AddModuleDbContext<CanvaDbContext>();
        services.AddScoped<Linkivi.Media.Contracts.ILibraryCopySource, CanvaLibraryCopies>();
        services.AddSingleton<CanvaConnection>();
        services.AddScoped<CanvaAccountService>();
        services.AddScoped<ICanvaAccount>(sp => sp.GetRequiredService<CanvaAccountService>());
        services.AddSingleton<CanvaTokenCache>();
        services.AddSingleton<CanvaExportQueue>();
        services.AddSingleton<CanvaProgress>();
        services.AddScoped<CanvaSession>();
        services.AddScoped<CanvaExportRun>();
        services.AddScoped<CanvaDesignChecker>();
        services.AddScoped<CanvaFolders>();
        services.AddScoped<Linkivi.Media.Contracts.IMediaUsage, CanvaMediaUsage>();
        services.AddScoped<ICanvaDesigns, CanvaDesignService>();
        services.AddHostedService<CanvaExportWorker>();
        services.AddSingleton<CanvaAutoUpdater>();
        services.AddHostedService(sp => sp.GetRequiredService<CanvaAutoUpdater>());
        switch (section.GetValue<string>(nameof(CanvaOptions.Source)) ?? "Web")
        {
            case "Web":
                services.AddSingleton<WebCanvaProvider>();
                services.AddSingleton<ICanvaProvider>(sp => sp.GetRequiredService<WebCanvaProvider>());
                services.AddSingleton<ICanvaDesignSource>(sp => sp.GetRequiredService<WebCanvaProvider>());
                break;
            case "Fake":
                fake = true;
                services.AddSingleton<FakeCanvaProvider>();
                services.AddSingleton<ICanvaProvider>(sp => sp.GetRequiredService<FakeCanvaProvider>());
                services.AddSingleton<FakeCanvaDesigns>();
                services.AddSingleton<ICanvaDesignSource>(sp => sp.GetRequiredService<FakeCanvaDesigns>());
                break;
            case var other:
                throw new InvalidOperationException($"Canva:Source '{other}' is unknown: use 'Web' or 'Fake'.");
        }
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        CanvaEndpoints.Map(endpoints, fake);
        CanvaDesignEndpoints.Map(endpoints, fake);
    }
}
