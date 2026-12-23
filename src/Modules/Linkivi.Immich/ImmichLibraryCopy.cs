using Linkivi.Immich.Contracts;
using Linkivi.Media.Contracts;
using Linkivi.Modularity;

namespace Linkivi.Immich;

/// <summary>
/// The copy of a photo or a video, done in the background as the member who asked for it: « Copier dans la médiathèque » (medias.md, rules 24
/// and 26), or kept with the contents of the lists when <see cref="Attached"/> (applications.md, rule 134; ADR 0048).
/// </summary>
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

    /// <summary>Kept with contents, out of the library and of the panel that follows the copies.</summary>
    public bool Attached { get; set; }

    /// <summary>The person closed it in the panel that follows the copies.</summary>
    public bool Closed { get; set; }

    public static ImmichLibraryCopy Of(ImmichItem item, Guid requestedBy, DateTimeOffset now) =>
        Of(item.Id, item.FileName, item.Kind == ImmichItemKind.Video, requestedBy, now);

    public static ImmichLibraryCopy Of(string itemId, string? fileName, bool video, Guid requestedBy, DateTimeOffset now)
    {
        var name = string.IsNullOrWhiteSpace(fileName) ? "Immich" : fileName;
        return new ImmichLibraryCopy
        {
            Id = Guid.CreateVersion7(),
            ItemId = itemId,
            Name = name.Length > NameMaxLength ? name[..NameMaxLength] : name,
            Video = video,
            State = ImmichCopyState.Waiting,
            RequestedAt = now,
            RequestedBy = requestedBy,
        };
    }
}
