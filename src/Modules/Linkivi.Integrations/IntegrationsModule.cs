using Linkivi.Integrations.Added;
using Linkivi.Integrations.Checks;
using Linkivi.Integrations.Console;
using Linkivi.Integrations.Contracts;
using Linkivi.Integrations.SignIn;
using Linkivi.Modularity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Linkivi.Integrations;

/// <summary>
/// The services plugged for the whole platform in the console (ADR 0035). Other modules reach them through <see cref="IIntegrations"/> and
/// <see cref="ISignInProviders"/>.
/// </summary>
public sealed class IntegrationsModule : IModule
{
    public const string SourceKey = "Integrations:Source";

    private bool fake;

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddModuleDbContext<IntegrationsDbContext>();
        services.AddSingleton<ServerSettings>();
        services.AddScoped<IIntegrations, IntegrationReader>();
        services.AddScoped<ISignInProviders, SignInProviders>();
        services.AddScoped<ProviderSettings>();
        services.AddScoped<AddedDirectory>();
        services.AddScoped<AddedSettings>();
        services.AddScoped<IPaymentKeys, Payments.PaymentKeysReader>();
        services.AddScoped<IPaymentWatch, Payments.PaymentWatch>();
        services.AddScoped<Payments.StripeSettings>();
        services.AddScoped<Storage.MediaStoreKeysReader>();
        services.AddScoped<IMediaStoreKeys>(provider => provider.GetRequiredService<Storage.MediaStoreKeysReader>());
        services.AddScoped<Storage.StorageSettings>();
        switch (configuration[SourceKey] ?? "Web")
        {
            case "Web":
                services.AddSingleton<ICredentialsCheck, WebCredentialsCheck>();
                services.AddSingleton<Payments.IStripeAccount, Payments.WebStripeAccount>();
                services.AddSingleton<IIdentityExchange, WebIdentityExchange>();
                services.AddHttpClient(WebIdentityExchange.Client, client =>
                    {
                        client.Timeout = TimeSpan.FromSeconds(10);
                        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
                        client.DefaultRequestHeaders.UserAgent.ParseAdd("Linkivi");
                    })
                    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
                services.AddSingleton<IProviderDiscovery, WebProviderDiscovery>();
                services.AddHttpClient(WebIdentityExchange.Guarded, client =>
                    {
                        client.Timeout = TimeSpan.FromSeconds(10);
                        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
                        client.DefaultRequestHeaders.UserAgent.ParseAdd("Linkivi");
                        client.MaxResponseContentBufferSize = 1024 * 1024;
                    })
                    .ConfigurePrimaryHttpMessageHandler(() =>
                        new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false, ConnectCallback = SafeAddress.ConnectAsync });
                break;
            case "Fake" when string.Equals(configuration[HostDefaults.EnvironmentKey], Environments.Production, StringComparison.OrdinalIgnoreCase):
                throw new InvalidOperationException($"{SourceKey} 'Fake' lets anyone sign in as anyone: it is refused in Production.");
            case "Fake":
                fake = true;
                services.AddSingleton<ICredentialsCheck, FakeCredentialsCheck>();
                services.AddSingleton<Payments.IStripeAccount, Payments.FakeStripeAccount>();
                services.AddSingleton<IIdentityExchange, FakeIdentityExchange>();
                services.AddSingleton<IProviderDiscovery, FakeProviderDiscovery>();
                break;
            case var other:
                throw new InvalidOperationException($"{SourceKey} '{other}' is unknown: use 'Web' or 'Fake'.");
        }
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        AddedLogo.Map(endpoints);
        if (fake)
        {
            FakeSignInPage.Map(endpoints);
        }
    }
}
