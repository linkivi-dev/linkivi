namespace Linkivi.Organizations.Contracts;

/// <summary>The one role a member has in an organization (spec organisations.md, « Modèle de rôles »).</summary>
public enum MemberRole
{
    Owner,
    Admin,
    Editor,
    Viewer,
}
