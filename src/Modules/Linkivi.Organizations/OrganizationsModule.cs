using Linkivi.Modularity;
using Linkivi.Organizations.Billing;
using Linkivi.Organizations.Contracts;
using Linkivi.Organizations.Journal;
using Linkivi.Organizations.Management;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Linkivi.Organizations;

public sealed class OrganizationsModule : IModule
{
    private bool fakePayments;

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddModuleDbContext<OrganizationsDbContext>();
        services.AddScoped<OrganizationDirectory>();
        services.AddScoped<IOrganizationDirectory>(provider => provider.GetRequiredService<OrganizationDirectory>());
        services.AddSingleton<NewAccountPlan>();
        services.AddScoped<OrganizationAccess>();
        services.AddScoped<ZoneService>();
        services.AddScoped<OrganizationSettings>();
        services.AddScoped<MemberService>();
        services.AddScoped<InvitationService>();
        services.AddScoped<IInvitations, Invitations>();
        services.AddScoped<JournalWriter>();
        services.AddScoped<JournalReader>();
        services.AddScoped<IActivityJournal, ActivityJournal>();
        services.AddScoped<OwnershipService>();
        services.AddHostedService<JournalCleanup>();
        services.AddScoped<IOffers, CurrentOffer>();
        services.AddScoped<IOfferLimits, OfferLimitsReader>();
        services.AddScoped<Offers.OfferReader>();
        services.AddScoped<Console.PlatformAccess>();
        services.AddScoped<Console.ClientReader>();
        services.AddScoped<Console.HomeReader>();
        services.AddScoped<Console.ClientActions>();
        services.AddScoped<Console.OfferPrices>();
        services.AddHostedService<Offers.OfferWorker>();
        services.AddScoped<BillingCatalog>();
        services.AddScoped<SubscriptionSync>();
        services.AddScoped<BillingService>();
        services.AddScoped<IScreenBilling, ScreenBilling>();
        services.AddScoped<ICardSubscriptions, CardSubscriptions>();
        switch (configuration["Billing:Source"] ?? "Stripe")
        {
            case "Stripe":
                services.AddScoped<IPaymentProvider, StripePaymentProvider>();
                break;
            case "Fake":
                fakePayments = true;
                services.AddSingleton<IPaymentProvider, FakePaymentProvider>();
                break;
            case var other:
                throw new InvalidOperationException($"Billing:Source '{other}' is unknown: use 'Stripe' or 'Fake'.");
        }
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints) => BillingEndpoints.Map(endpoints, fakePayments);
}
