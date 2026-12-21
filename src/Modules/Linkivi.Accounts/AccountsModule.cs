using Linkivi.Accounts.Contracts;
using Linkivi.Accounts.Data;
using Linkivi.Accounts.Emails;
using Linkivi.Accounts.Session;
using Linkivi.Modularity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Linkivi.Accounts;

public sealed class AccountsModule : IModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddModuleDbContext<AccountsDbContext>();
        services.AddLinkiviIdentity();

        var member = new AuthorizationPolicyBuilder().RequireAuthenticatedUser()
            .AddRequirements(new OrganizationMemberRequirement()).Build();
        services.AddAuthorizationBuilder()
            .AddPolicy(AccessPolicies.SignedIn, policy => policy.RequireAuthenticatedUser())
            .AddPolicy(AccessPolicies.Platform, policy => policy.RequireAuthenticatedUser().AddRequirements(new PlatformTeamRequirement()))
            .SetDefaultPolicy(member)
            .SetFallbackPolicy(member);
        services.AddScoped<IAuthorizationHandler, OrganizationMemberHandler>();
        services.AddScoped<IAuthorizationHandler, PlatformTeamHandler>();

        services.AddScoped<SignedInPerson>();
        services.AddScoped<ISignedInPerson>(provider => provider.GetRequiredService<SignedInPerson>());
        services.AddScoped<IActingPerson, ActingPerson>();
        services.AddScoped<AccountPreferences>();
        services.AddScoped<IAccountPreferences>(provider => provider.GetRequiredService<AccountPreferences>());
        services.AddMemoryCache();
        services.AddSingleton<SignInGuard>();
        services.AddScoped<IAccountDirectory, AccountDirectory>();
        services.AddScoped<IProviderIdentities, Providers.ProviderIdentities>();
        services.AddScoped<AccountService>();
        services.AddScoped<PasswordService>();
        services.AddScoped<AccountEmails>();
        services.AddScoped<OfferEmails>();
        services.AddScoped<AccountLinks>();
        services.AddScoped<IInvitationMailer, InvitationMailer>();
        services.AddScoped<InvitationAccounts>();
        services.AddScoped<IPasswordConfirmation, PasswordConfirmation>();
        services.AddScoped<IOwnershipMailer, OwnershipMailer>();
        services.AddScoped<IOfferMailer, OfferMailer>();
        services.AddScoped<Pages.FieldCheck>();
        services.AddSingleton<Providers.ProviderCookies>();
        services.AddScoped<Providers.ProviderAccounts>();
        services.AddScoped<Providers.AccountLogins>();
        services.AddHostedService<SuperAdminSeeder>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        AccountEndpoints.Map(endpoints);
        Providers.ProviderEndpoints.Map(endpoints);
    }
}
