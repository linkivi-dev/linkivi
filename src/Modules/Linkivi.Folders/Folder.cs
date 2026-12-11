using Linkivi.Folders.Contracts;
using Linkivi.Modularity;

namespace Linkivi.Folders;

/// <summary>A folder of a page. A deleted one stays a day, with the items it held, for « Annuler ».</summary>
internal sealed class Folder : IOrganizationOwned
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public FolderKind Kind { get; set; }

    public string Name { get; set; } = "";

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? DeletedAt { get; set; }

    /// <summary>The items it held when it was deleted.</summary>
    public List<Guid> Returned { get; set; } = [];
}

/// <summary>An item of a page put in a folder: at most one folder per item.</summary>
internal sealed class FolderItem : IOrganizationOwned
{
    public Guid OrganizationId { get; set; }

    public FolderKind Kind { get; set; }

    public Guid ItemId { get; set; }

    public Guid FolderId { get; set; }

    public DateTimeOffset PlacedAt { get; set; }
}
