using Linkivi.Accounts.Contracts;
using Linkivi.Accounts.Session;
using Linkivi.Host.Components;
using Linkivi.Host.Localization;
using Linkivi.Host.Waiting;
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
        app.MapStaticAssets().AllowAnonymous().WithMetadata(WithoutSignedInPerson.Instance);
        app.MapRazorComponents<App>().AddAdditionalAssemblies(ModuleCatalog.PageAssemblies);
        WaitingScreen.Map(app);
        app.MapHealthChecks("/health").AllowAnonymous().WithMetadata(WithoutSignedInPerson.Instance);
        app.MapCultureEndpoint();
        app.MapThemeEndpoint();
        app.MapModules();
        return app;
    }
}
