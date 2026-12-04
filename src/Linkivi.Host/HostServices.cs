using System.Text.Json.Serialization;
using Linkivi.Host.Health;
using Linkivi.Modularity;

namespace Linkivi.Host;

internal static class HostServices
{
    public const string ConnectionStringName = "Linkivi";

    public static WebApplicationBuilder AddLinkiviServices(this WebApplicationBuilder builder)
    {
        var connectionString = builder.Configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"ConnectionStrings:{ConnectionStringName} is missing. Set it with 'dotnet user-secrets' locally " +
                $"or with the ConnectionStrings__{ConnectionStringName} environment variable on a server.");
        }

        builder.Services.AddNpgsqlDataSource(connectionString);

        // First hosted service: later ones (session keys, super-administrator) read migrated tables.
        if (builder.Configuration.GetValue("Database:MigrateOnStartup", defaultValue: true))
        {
            builder.Services.AddHostedService<ModuleMigrationService>();
        }

        builder.Services.AddHealthChecks().AddCheck<PostgresHealthCheck>("postgres", tags: [], timeout: TimeSpan.FromSeconds(5));
        builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");
        builder.Services.AddRazorComponents();
        builder.Services.AddScoped<Components.Home.HomeReader>();
        builder.Services.AddScoped<Ui.IGettingStarted, Components.Home.GettingStarted>();

        // The JSON APIs (player contract) read numbers as numbers only: the contract says « integer », not « integer or string ».
        builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);
        builder.Services.AddCascadingAuthenticationState();
        builder.AddHostProtection();
        builder.Services.AddModules(builder.Configuration, ModuleCatalog.All);
        return builder;
    }
}
