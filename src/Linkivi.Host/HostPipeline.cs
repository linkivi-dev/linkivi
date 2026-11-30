using Linkivi.Accounts.Session;
using Linkivi.Host.Components;
using Linkivi.Host.Localization;
using Linkivi.Modularity;
using Linkivi.Ui;

namespace Linkivi.Host;

internal static class HostPipeline
{
    public static WebApplication UseLinkiviPipeline(this WebApplication app)
    {
        app.UseForwardedHeaders();
        app.UseRateLimiter();
        app.UseRequestLocalization(Cultures.RequestLocalizationOptions());
        app.UseAuthentication();
        app.UseSignedInPerson();
        app.UseAuthorization();
        app.UseAntiforgery();
        app.MapStaticAssets().AllowAnonymous();
        app.MapRazorComponents<App>().AddAdditionalAssemblies(ModuleCatalog.PageAssemblies);
        app.MapHealthChecks("/health").AllowAnonymous();
        app.MapCultureEndpoint();
        app.MapModules();
        return app;
    }
}
