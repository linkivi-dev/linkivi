using Linkivi.Host.Components;
using Linkivi.Host.Localization;
using Linkivi.Modularity;

namespace Linkivi.Host;

internal static class HostPipeline
{
    public static WebApplication UseLinkiviPipeline(this WebApplication app)
    {
        app.UseRequestLocalization(Cultures.RequestLocalizationOptions());
        app.UseAntiforgery();
        app.MapStaticAssets();
        app.MapRazorComponents<App>();
        app.MapHealthChecks("/health");
        app.MapCultureEndpoint();
        app.MapModules();
        return app;
    }

    public static async Task MigrateOnStartupAsync(this WebApplication app)
    {
        if (app.Configuration.GetValue("Database:MigrateOnStartup", defaultValue: true))
        {
            await app.Services.MigrateModulesAsync().ConfigureAwait(false);
        }
    }
}
