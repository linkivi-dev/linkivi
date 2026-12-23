using Linkivi.Media.Contracts;

namespace Linkivi.Playlists.Picked;

/// <summary>Why nothing could be added from a source (applications.md, rules 131 and 134).</summary>
public enum PickProblem
{
    Down,
    Lost,
    Gone,
    StorageFull,
    TooMany,
}

/// <summary>What the add window chose: the media, or what stands for them until their copy is ready; or the problem, and the source it comes from.</summary>
internal sealed record PickedChoice(IReadOnlyList<Guid> Ids, PickProblem? Problem = null, string? Source = null);

/// <summary>A choice of the add window as posted: « immich:{id} », « google-drive:{id} » or « canva:{id} »; a media of the library is its id alone.</summary>
internal static class PickedToken
{
    public static string Of(string source, string fileId) => $"{source}:{fileId}";

    public static (string Source, string FileId)? Read(string value) =>
        value.IndexOf(':', StringComparison.Ordinal) is > 0 and var at && at < value.Length - 1 && PickedFiles.Sources.Contains(value[..at])
            ? (value[..at], value[(at + 1)..])
            : null;
}

public enum PickedState
{
    Ready,
    Copying,
    Converting,
    Failed,
}

/// <summary>
/// Where the media of a content or of a slideshow comes from, for its row and its window (applications.md, rules 135 and 137):
/// <paramref name="Page"/> of <paramref name="Pages"/> for a Canva design shown as images; <paramref name="Problem"/> tells why the last copy
/// failed, also when an earlier one still plays.
/// </summary>
public sealed record PickedView(
    Guid Id, string Source, string FileId, string Name, bool Video, int Page, int Pages, PickedState State, LibraryCopyProblem Problem, DateTimeOffset? CopiedAt)
{
    /// <summary>Nothing to play yet: the content shows the mark of its source, and is not published.</summary>
    public bool Waiting => CopiedAt is null;

    /// <summary>Its thumbnail while nothing is copied, read from the source through Linkivi; null for Canva, whose thumbnails do not last.</summary>
    public string? Thumbnail => Source switch
    {
        Applications.Immich => $"{Immich.Contracts.IImmichAlbums.FilePath}/{Uri.EscapeDataString(FileId)}",
        Applications.GoogleDrive => $"/google/files/{Uri.EscapeDataString(FileId)}/thumbnail",
        _ => null,
    };
}
