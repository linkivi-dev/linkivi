using System.Text.Json;
using Linkivi.Immich.Contracts;
using Linkivi.Media.Contracts;
using Linkivi.Modularity;

namespace Linkivi.Immich;

/// <summary>
/// The copy of an album asked for by a member (applications.md, rule 112; ADR 0039): done in the background by <see cref="ImmichCopyWorker"/>,
/// as that member. Its files are media kept with the content, out of the library.
/// </summary>
internal sealed class ImmichCopyJob : IOrganizationOwned
{
    public const int NameMaxLength = 200;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public string AlbumId { get; set; } = "";

    public string AlbumName { get; set; } = "";

    public DateTimeOffset AlbumChangedAt { get; set; }

    /// <summary>How many of the most recent items: <see cref="IImmichCopies.MaxItems"/> for « Tout l'album ».</summary>
    public int Count { get; set; }

    public ImmichCopyState State { get; set; }

    public ImmichCopyProblem Problem { get; set; }

    /// <summary>The items to copy, known once the album is read.</summary>
    public int Total { get; set; }

    /// <summary>The items copied so far, in JSON (<see cref="ImmichCopiedItem"/>), the most recent first.</summary>
    public string Items { get; set; } = "[]";

    /// <summary>The items a content already has, in JSON: still in the album, they are kept and not copied again.</summary>
    public string Kept { get; set; } = "[]";

    /// <summary>The items a limit of the offer refused, in JSON (<see cref="ImportedFile"/>).</summary>
    public string Refused { get; set; } = "[]";

    public DateTimeOffset RequestedAt { get; set; }

    /// <summary>The member who asked for it: the copy is made with their rights.</summary>
    public Guid RequestedBy { get; set; }

    public DateTimeOffset? CopiedAt { get; set; }

    public static string Write(IReadOnlyList<ImmichCopiedItem> items) => JsonSerializer.Serialize(items, Json);

    public static List<ImmichCopiedItem> Read(string json) => JsonSerializer.Deserialize<List<ImmichCopiedItem>>(json, Json) ?? [];

    public static string WriteRefused(IReadOnlyList<ImportedFile> files) => JsonSerializer.Serialize(files, Json);

    public ImmichCopyView View()
    {
        var items = Read(Items);
        return new(Id, AlbumId, AlbumName, State, items.Count, Total, items, CopiedAt, AlbumChangedAt, Problem)
        {
            Refused = JsonSerializer.Deserialize<List<ImportedFile>>(Refused, Json) ?? [],
        };
    }
}
