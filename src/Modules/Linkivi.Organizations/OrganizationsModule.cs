using Linkivi.Modularity;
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
        services.AddScoped<Offers.OfferReader>();
        services.AddScoped<Console.PlatformAccess>();
        services.AddScoped<Console.ClientReader>();
        services.AddScoped<Console.ClientActions>();
        services.AddHostedService<Offers.OfferWorker>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
    }
}
