namespace Linkivi.Organizations.Contracts;

/// <summary>The one role a member has in an organization (spec organisations.md, « Modèle de rôles »).</summary>
public enum MemberRole
{
    Owner,
    Admin,
    Editor,
    Viewer,
}

public static class MemberRoles
{
    /// <summary>The owner and the administrators manage the organization: zones, settings, members (rule 4, 21).</summary>
    public static bool ManagesOrganization(this MemberRole role) => role is MemberRole.Owner or MemberRole.Admin;
}
