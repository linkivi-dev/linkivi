using Linkivi.Immich.Contracts;
using Linkivi.Media.Contracts;
using Linkivi.Modularity;

namespace Linkivi.Immich;

/// <summary>« Copier dans la médiathèque » of a photo or a video (medias.md, rules 24 and 26), done in the background as the member who asked for it.</summary>
internal sealed class ImmichLibraryCopy : IOrganizationOwned
{
    public const int NameMaxLength = 200;

    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public string ItemId { get; set; } = "";

    /// <summary>The name of the file in Immich.</summary>
    public string Name { get; set; } = "";

    public bool Video { get; set; }

    public ImmichCopyState State { get; set; }

    public LibraryCopyProblem Problem { get; set; }

    /// <summary>The weight and the length of a file the offer refused, to say how far it is.</summary>
    public long Size { get; set; }

    public double Seconds { get; set; }

    /// <summary>The media it made.</summary>
    public Guid? MediaId { get; set; }

    public DateTimeOffset RequestedAt { get; set; }

    /// <summary>The member who asked for it: the copy is made with their rights.</summary>
    public Guid RequestedBy { get; set; }

    /// <summary>The person closed it in the panel that follows the copies.</summary>
    public bool Closed { get; set; }
}
