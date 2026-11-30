namespace Linkivi.Modularity;

/// <summary>
/// An entity that belongs to one organization. Module contexts only read the rows of the
/// current organization, and stamp new rows with it.
/// </summary>
public interface IOrganizationOwned
{
    Guid OrganizationId { get; set; }
}
