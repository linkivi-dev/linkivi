using Linkivi.Accounts.Contracts;
using Linkivi.Modularity;
using Linkivi.Monitoring.Alerts;
using Linkivi.Monitoring.Application;
using Linkivi.Monitoring.Data;
using Linkivi.Monitoring.Deploy;
using Linkivi.Monitoring.Errors;
using Linkivi.Monitoring.Health;
using Linkivi.Monitoring.Pages;
using Linkivi.Monitoring.Probes;
using Linkivi.Ui;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Linkivi.Monitoring;

/// <summary>Watches the server and tells the Linkivi team (administration.md, rules 28 to 38; ADR 0047 and 0050).</summary>
public sealed class MonitoringModule : IModule
{
    /// <summary>For a watch from outside: says only whether a light is red.</summary>
    public const string OutsidePath = "/health/server";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(MonitoringOptions.Section);
        services.Configure<MonitoringOptions>(section);
        services.TryAddSingleton(TimeProvider.System);
        services.AddModuleDbContext<MonitoringDbContext>();
        switch (section.GetValue<string>(nameof(MonitoringOptions.Source)) ?? "Server")
        {
            case "Server":
                services.AddSingleton<CertificateReader>();
                services.AddSingleton<IServerProbe, LinuxServerProbe>();
                services.AddSingleton<IServerCommands, SocketServerCommands>();
                services.AddSingleton<IReleaseSource, GitHubReleaseSource>();
                services.AddHttpClient(GitHubReleaseSource.Client, client =>
                {
                    client.Timeout = TimeSpan.FromSeconds(5);
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("Linkivi");
                    client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
                });
                break;
            case "Fake":
                services.AddSingleton<FakeServerProbe>();
                services.AddSingleton<IServerProbe>(sp => sp.GetRequiredService<FakeServerProbe>());
                services.AddSingleton<FakeServerCommands>();
                services.AddSingleton<IServerCommands>(sp => sp.GetRequiredService<FakeServerCommands>());
                services.AddSingleton<FakeReleaseSource>();
                services.AddSingleton<IReleaseSource>(sp => sp.GetRequiredService<FakeReleaseSource>());
                break;
            case var other:
                throw new InvalidOperationException($"Monitoring:Source '{other}' is unknown: use 'Server' or 'Fake'.");
        }

        services.AddSingleton<ErrorLog>();
        services.AddSingleton<ILoggerProvider>(sp => sp.GetRequiredService<ErrorLog>());
        services.AddScoped<ErrorBook>();
        services.AddSingleton<CallWatch>();
        services.AddSingleton<ApplicationMemory>();
        services.AddScoped<ApplicationProbe>();
        services.AddSingleton<HealthChecker>();
        services.AddSingleton<IConsoleProblems>(sp => sp.GetRequiredService<HealthChecker>());
        services.AddSingleton<UnsavedAlerts>();
        services.AddScoped<HealthWords>();
        services.AddScoped<IServerProblems, ServerProblems>();
        services.AddScoped<AlertWriter>();
        services.AddScoped<AlertService>();
        services.AddHostedService<HealthWatch>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints) =>
        // Outside watches often ask for the headers only.
        endpoints.MapMethods(OutsidePath, [HttpMethods.Get, HttpMethods.Head], (HealthChecker checker) => checker.Healthy
                ? Results.Text("OK")
                : Results.Text("Problem", statusCode: StatusCodes.Status503ServiceUnavailable))
            .AllowAnonymous().WithMetadata(WithoutSignedInPerson.Instance).ExcludeFromDescription();
}
