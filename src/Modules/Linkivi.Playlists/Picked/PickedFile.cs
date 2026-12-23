using Linkivi.Media.Contracts;
using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists.Picked;

/// <summary>
/// An image or a video of Immich, Google Drive or Canva shown by Image, Vidéo or Diaporama contents (applications.md, rules 131 to 138;
/// ADR 0048): one row per file and per company, so that every content shares one copy. Until <see cref="MediaId"/> is known, the contents
/// keep <see cref="Id"/> in its place.
/// </summary>
internal sealed class PickedFile : IOrganizationOwned
{
    public const int NameMaxLength = 250;

    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    /// <summary>The application it comes from: <see cref="Applications.Canva"/>, <see cref="Applications.Immich"/> or <see cref="Applications.GoogleDrive"/>.</summary>
    public required string Source { get; set; }

    /// <summary>The id of the file, of the item or of the design in its source.</summary>
    public required string FileId { get; set; }

    /// <summary>The page of a Canva design shown as an image, from 1; 0 for the rest.</summary>
    public int Page { get; set; }

    public bool Video { get; set; }

    public required string Name { get; set; }

    /// <summary>The copy the contents show; null until the first one is ready.</summary>
    public Guid? MediaId { get; set; }

    /// <summary>A copy that arrived and is being converted.</summary>
    public Guid? NextMediaId { get; set; }

    /// <summary>The export or the copy awaited from the module of the source.</summary>
    public Guid? CopyId { get; set; }

    public DateTimeOffset? CopiedAt { get; set; }

    /// <summary>When the original last copied, or refused, had been changed in its source; null when it was never read.</summary>
    public DateTimeOffset? SourceUpdatedAt { get; set; }

    /// <summary>When the original of <see cref="MediaId"/> had been changed in its source: the version the contents show.</summary>
    public DateTimeOffset? CopiedVersion { get; set; }

    /// <summary>The page left its Canva design: it joins the slideshows again if it comes back (rule 136).</summary>
    public bool Left { get; set; }

    /// <summary>Why the last copy failed.</summary>
    public LibraryCopyProblem Problem { get; set; }

    public DateTimeOffset RequestedAt { get; set; }

    /// <summary>The member the copy is made for, with the rights they have (ADR 0017).</summary>
    public Guid RequestedBy { get; set; }

    public bool Running => CopyId is not null || NextMediaId is not null;

    /// <summary>What the contents keep as their media: the copy, or this row until it is ready.</summary>
    public Guid Shown => MediaId ?? Id;

    /// <summary>The ids among <paramref name="ids"/> that stand for a file of this type not ready yet.</summary>
    public static async Task<IReadOnlySet<Guid>> PlaceholdersAsync(PlaylistsDbContext db, IEnumerable<Guid> ids, MediaType type, CancellationToken cancellationToken)
    {
        var wanted = ids.ToList();
        var video = type == MediaType.Video;
        return await db.PickedFiles.Where(f => wanted.Contains(f.Id) && f.Video == video).Select(f => f.Id).ToHashSetAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Every id that stands for a file not ready yet: never published, never drawn as a media.</summary>
    public static async Task<IReadOnlySet<Guid>> PlaceholdersAsync(PlaylistsDbContext db, CancellationToken cancellationToken) =>
        await db.PickedFiles.Select(f => f.Id).ToHashSetAsync(cancellationToken).ConfigureAwait(false);
}
