namespace Linkivi.Media.Contracts;

/// <summary>The account or the server a copy into the library comes from.</summary>
public enum LibraryCopyOrigin
{
    Canva,
    Google,
    Immich,
}

public enum LibraryCopyStep
{
    /// <summary>Asked for, or the other side makes the files: how far it is, is not known.</summary>
    Preparing,
    Copying,

    /// <summary>The video is in the library and is converted for the screens.</summary>
    Converting,
    Done,
    Failed,
}

/// <summary>Why a copy into the library failed: the other side silent, to reconnect, or without the file any more, the file refused, or a limit of the offer.</summary>
public enum LibraryCopyProblem
{
    None,
    Down,
    Lost,
    Gone,
    Refused,
    TooHeavy,
    TooLong,
    StorageFull,
}

/// <summary>
/// A « Copier dans la médiathèque » as its module keeps it (medias.md, rule 26). <see cref="Pages"/> is 0 for a photo, a video or a file not yet
/// counted; <see cref="Media"/> are the media already in the library.
/// </summary>
public sealed record LibraryCopy(Guid Id, LibraryCopyOrigin Origin, string ItemId, string Name, LibraryCopyStep Step, Guid RequestedBy, DateTimeOffset RequestedAt)
{
    public bool Video { get; init; }

    /// <summary>How far the file being copied is, when known.</summary>
    public int? Percent { get; init; }

    public int Pages { get; init; }

    public IReadOnlyList<Guid> Media { get; init; } = [];

    public LibraryCopyProblem Problem { get; init; }

    /// <summary>The weight and the length of a file the offer refused, when known.</summary>
    public long Size { get; init; }

    public double Seconds { get; init; }

    /// <summary>The person closed it in the panel that follows the copies.</summary>
    public bool Closed { get; init; }
}

/// <summary>Implemented by each module that copies into the library (Canva, Google, Immich); within the current organization only.</summary>
public interface ILibraryCopySource
{
    LibraryCopyOrigin Origin { get; }

    /// <summary>The last copy of each of these items.</summary>
    Task<IReadOnlyList<LibraryCopy>> LastAsync(IReadOnlyCollection<string> itemIds, CancellationToken cancellationToken = default);

    /// <summary>The copies under way, and those asked for by <paramref name="accountId"/> since a while that this person did not close.</summary>
    Task<IReadOnlyList<LibraryCopy>> FollowedAsync(Guid accountId, DateTimeOffset since, CancellationToken cancellationToken = default);

    /// <summary>Stops a copy under way and forgets it, with what it brought; false when there is nothing left to stop.</summary>
    Task<bool> CancelAsync(Guid id, Guid accountId, CancellationToken cancellationToken = default);

    /// <summary>Takes ended copies out of the panel of this person: one, or all of them when <paramref name="id"/> is null.</summary>
    Task CloseAsync(Guid? id, Guid accountId, CancellationToken cancellationToken = default);
}

/// <summary>
/// A copy as the pages show it, in the language of the person: <see cref="Label"/> says where it is (« Copie… », « Page 5 sur 12 »),
/// <see cref="Why"/> why it failed, <see cref="Link"/> what the owner may do when the offer refused the file.
/// </summary>
public sealed record LibraryCopyView(Guid Id, LibraryCopyOrigin Origin, string ItemId, string Name, LibraryCopyStep Step, string Label)
{
    /// <summary>Asked for by the person who looks: only they stop it.</summary>
    public bool Mine { get; init; }

    public int? Percent { get; init; }

    /// <summary>The media of the library it made, those still there.</summary>
    public IReadOnlyList<Guid> Media { get; init; } = [];

    /// <summary>One image per page.</summary>
    public bool Several { get; init; }

    public string? Why { get; init; }

    public string? LinkText { get; init; }

    public string? Link { get; init; }

    public bool Busy => Step is LibraryCopyStep.Preparing or LibraryCopyStep.Copying or LibraryCopyStep.Converting;

    /// <summary>The conversion of a video, once started, goes to its end.</summary>
    public bool CanCancel => Mine && Step is (LibraryCopyStep.Preparing or LibraryCopyStep.Copying);

    /// <summary>A copy cut halfway goes on from the pages it brought.</summary>
    public bool Resumes => Step == LibraryCopyStep.Failed && Media.Count > 0;
}

/// <summary>What the pages show of the copies into the library, wherever they come from (medias.md, rule 26).</summary>
public interface ILibraryCopies
{
    /// <summary>Where the browser reads how far the copies are; « /{id}/cancel », « /{id}/open » and « /close » act on them.</summary>
    const string Path = "/media/copies";

    /// <summary>The last copy of each of these items, by item; nothing for one whose media have left the library since.</summary>
    Task<IReadOnlyDictionary<string, LibraryCopyView>> LastAsync(LibraryCopyOrigin origin, IReadOnlyCollection<string> itemIds, CancellationToken cancellationToken = default);

    /// <summary>The copies under way in the organization, and the ended ones of the person, not closed yet; the oldest first.</summary>
    Task<IReadOnlyList<LibraryCopyView>> FollowedAsync(CancellationToken cancellationToken = default);

    Task CancelAsync(Guid id, CancellationToken cancellationToken = default);

    Task CloseAsync(Guid? id, CancellationToken cancellationToken = default);
}
