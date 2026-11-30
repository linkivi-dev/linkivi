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
