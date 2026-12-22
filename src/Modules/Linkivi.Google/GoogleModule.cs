using Linkivi.Google.Contracts;
using Linkivi.Modularity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Linkivi.Google;

/// <summary>
/// The Google account of each company, the files it chose and their copies (ADR 0043). Other modules reach them through
/// <see cref="IGoogleAccount"/>, <see cref="IGoogleFiles"/> and <see cref="IGoogleSheets"/>.
/// </summary>
public sealed class GoogleModule : IModule
{
    private bool fake;

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(GoogleOptions.Section);
        services.Configure<GoogleOptions>(section);
        services.TryAddSingleton(TimeProvider.System);
        services.AddModuleDbContext<GoogleDbContext>();
        services.AddScoped<Linkivi.Media.Contracts.ILibraryCopySource, GoogleLibraryCopies>();
        services.AddSingleton<GoogleConnection>();
        services.AddScoped<GoogleAccountService>();
        services.AddScoped<IGoogleAccount>(sp => sp.GetRequiredService<GoogleAccountService>());
        services.AddSingleton<GoogleTokenCache>();
        services.AddSingleton<GoogleCopyQueue>();
        services.AddScoped<GoogleSession>();
        services.AddScoped<GoogleCopyRun>();
        services.AddScoped<GoogleFileChecker>();
        services.AddScoped<GoogleFileService>();
        services.AddScoped<IGoogleFiles>(sp => sp.GetRequiredService<GoogleFileService>());
        services.AddSingleton<GoogleSheetLocks>();
        services.AddScoped<IGoogleSheets, GoogleSheetReader>();
        services.AddScoped<Linkivi.Media.Contracts.IMediaUsage, GoogleMediaUsage>();
        services.AddHostedService<GoogleCopyWorker>();
        services.AddSingleton<GoogleAutoUpdater>();
        services.AddHostedService(sp => sp.GetRequiredService<GoogleAutoUpdater>());
        switch (section.GetValue<string>(nameof(GoogleOptions.Source)) ?? "Web")
        {
            case "Web":
                services.AddSingleton<IGoogleProvider, WebGoogleProvider>();
                services.AddSingleton<IGoogleFileSource, WebGoogleFiles>();
                break;
            case "Fake" when string.Equals(configuration[HostDefaults.EnvironmentKey], Environments.Production, StringComparison.OrdinalIgnoreCase):
                throw new InvalidOperationException("Google:Source 'Fake' connects any account: it is refused in Production.");
            case "Fake":
                fake = true;
                services.AddSingleton<FakeGoogleProvider>();
                services.AddSingleton<IGoogleProvider>(sp => sp.GetRequiredService<FakeGoogleProvider>());
                services.AddSingleton<FakeGoogleFiles>();
                services.AddSingleton<IGoogleFileSource>(sp => sp.GetRequiredService<FakeGoogleFiles>());
                break;
            case var other:
                throw new InvalidOperationException($"Google:Source '{other}' is unknown: use 'Web' or 'Fake'.");
        }
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        GoogleEndpoints.Map(endpoints, fake);
        GoogleFileEndpoints.Map(endpoints, fake);
    }
}
