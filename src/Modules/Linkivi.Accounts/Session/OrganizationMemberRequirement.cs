using Linkivi.Modularity;
using Microsoft.AspNetCore.Authorization;

namespace Linkivi.Accounts.Session;

/// <summary>The request works in an organization the signed-in person belongs to.</summary>
internal sealed class OrganizationMemberRequirement : IAuthorizationRequirement;

internal sealed class OrganizationMemberHandler(ICurrentOrganization current) : AuthorizationHandler<OrganizationMemberRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, OrganizationMemberRequirement requirement)
    {
        if (current.OrganizationId is not null)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}

/// <summary>The signed-in person is the Linkivi team (administration.md, « Droits »).</summary>
internal sealed class PlatformTeamRequirement : IAuthorizationRequirement;

internal sealed class PlatformTeamHandler(Linkivi.Accounts.Contracts.ISignedInPerson person) : AuthorizationHandler<PlatformTeamRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PlatformTeamRequirement requirement)
    {
        if (person.Account?.IsSuperAdmin == true)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
