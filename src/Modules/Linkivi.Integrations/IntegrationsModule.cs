using Linkivi.Integrations.Checks;
using Linkivi.Integrations.Console;
using Linkivi.Integrations.Contracts;
using Linkivi.Modularity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Linkivi.Integrations;

/// <summary>The services plugged for the whole platform in the console (ADR 0035). Other modules reach them through <see cref="IIntegrations"/>.</summary>
public sealed class IntegrationsModule : IModule
{
    public const string SourceKey = "Integrations:Source";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddModuleDbContext<IntegrationsDbContext>();
        services.AddSingleton<ServerSettings>();
        services.AddScoped<IIntegrations, IntegrationReader>();
        services.AddScoped<ProviderSettings>();
        switch (configuration[SourceKey] ?? "Web")
        {
            case "Web":
                services.AddSingleton<ICredentialsCheck, WebCredentialsCheck>();
                break;
            case "Fake":
                services.AddSingleton<ICredentialsCheck, FakeCredentialsCheck>();
                break;
            case var other:
                throw new InvalidOperationException($"{SourceKey} '{other}' is unknown: use 'Web' or 'Fake'.");
        }
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
    }
}
