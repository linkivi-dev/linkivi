using Linkivi.Immich.Contracts;
using Linkivi.Modularity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Linkivi.Immich;

/// <summary>The Immich server of each company (ADR 0039). Other modules reach it through <see cref="IImmichAccount"/>.</summary>
public sealed class ImmichModule : IModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(ImmichOptions.Section);
        services.Configure<ImmichOptions>(section);
        services.TryAddSingleton(TimeProvider.System);
        services.AddModuleDbContext<ImmichDbContext>();
        services.AddScoped<Linkivi.Media.Contracts.ILibraryCopySource, ImmichLibraryCopies>();
        services.AddScoped<ImmichAccountService>();
        services.AddScoped<IImmichAccount>(sp => sp.GetRequiredService<ImmichAccountService>());
        services.AddScoped<ImmichKey>();
        services.AddScoped<IImmichAlbums, ImmichAlbumService>();
        services.AddScoped<IImmichCopies, ImmichCopyService>();
        services.AddScoped<ImmichCopyRun>();
        services.AddSingleton<ImmichCopyQueue>();
        services.AddSingleton<ImmichChecks>();
        services.AddHostedService<ImmichCopyWorker>();
        services.AddSingleton<ImmichLibraryCopyQueue>();
        services.AddScoped<ImmichLibraryCopyRun>();
        services.AddHostedService<ImmichLibraryCopyWorker>();
        services.AddSingleton<ImmichAutoUpdater>();
        services.AddHostedService(sp => sp.GetRequiredService<ImmichAutoUpdater>());
        switch (section.GetValue<string>(nameof(ImmichOptions.Source)) ?? "Web")
        {
            case "Web":
                services.AddSingleton<ImmichHttp>();
                services.AddSingleton<IImmichServer, WebImmichServer>();
                break;
            case "Fake" when string.Equals(configuration[HostDefaults.EnvironmentKey], Environments.Production, StringComparison.OrdinalIgnoreCase):
                throw new InvalidOperationException("Immich:Source 'Fake' answers for any server: it is refused in Production.");
            case "Fake":
                services.AddSingleton<FakeImmichServer>();
                services.AddSingleton<IImmichServer>(s => s.GetRequiredService<FakeImmichServer>());
                break;
            case var other:
                throw new InvalidOperationException($"Immich:Source '{other}' is unknown: use 'Web' or 'Fake'.");
        }
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints) => ImmichEndpoints.Map(endpoints);
}

/// <summary>The « Immich » section of the configuration.</summary>
internal sealed class ImmichOptions
{
    public const string Section = "Immich";

    /// <summary>« Web » (the real servers) or « Fake » (tests and demo, no network).</summary>
    public string Source { get; set; } = "Web";

    /// <summary>The longest wait for one answer of a server.</summary>
    public int TimeoutSeconds { get; set; } = 10;

    /// <summary>How often « Mise à jour automatique » looks at the albums used, in minutes (rule 117); 0 turns it off (tests).</summary>
    public int FollowMinutes { get; set; } = 1;
}
