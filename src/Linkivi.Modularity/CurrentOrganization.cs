namespace Linkivi.Modularity;

/// <summary>The organization the current request works in, if any.</summary>
public interface ICurrentOrganization
{
    Guid? OrganizationId { get; }
}

/// <summary>Per-request holder of the current organization, filled once the member is known.</summary>
public sealed class CurrentOrganization : ICurrentOrganization
{
    public Guid? OrganizationId { get; private set; }

    public void Enter(Guid organizationId)
    {
        if (OrganizationId is { } current && current != organizationId)
        {
            throw new InvalidOperationException("The current organization is already set for this request.");
        }

        OrganizationId = organizationId;
    }
}
