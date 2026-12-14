using Linkivi.Modularity;

namespace Linkivi.Canva;

/// <summary>
/// The settings of Canva for a company (applications.md, rule 101): « Mise à jour automatique », on when there is no row, so it is on at the
/// installation and for the companies that had Canva before.
/// </summary>
internal sealed class CanvaPreference : IOrganizationOwned
{
    public Guid OrganizationId { get; set; }

    public bool AutoUpdate { get; set; } = true;
}

/// <summary>The Canva folder a member had open the last time they added a design (applications.md, rule 100): the ids from the top, « / » between them.</summary>
internal sealed class CanvaFolderPlace : IOrganizationOwned
{
    public const int PathMaxLength = 1000;

    public Guid OrganizationId { get; set; }

    public Guid AccountId { get; set; }

    public string Path { get; set; } = "";
}
