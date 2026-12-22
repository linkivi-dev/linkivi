using Linkivi.Media.Contracts;

namespace Linkivi.Immich.Contracts;

/// <summary>
/// The albums of the company's Immich server, read for the tab « Immich » of Médias (medias.md, rule 24; ADR 0039): nothing is kept while
/// browsing; thumbnails and previews go through <see cref="FilePath"/>.
/// </summary>
public interface IImmichAlbums
{
    /// <summary>The thumbnail (<c>?size=preview</c> for the large one, <c>video</c> for a video that plays) of an item, read through Linkivi.</summary>
    const string FilePath = "/immich/items";

    /// <summary>The most an album shows at once (« Afficher plus » adds as many).</summary>
    const int Page = 60;

    /// <summary>The albums of the account, the most recently changed first.</summary>
    Task<ImmichAlbumList> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>An album and its <paramref name="count"/> most recent items, of one kind or both.</summary>
    Task<ImmichAlbumPage> OpenAsync(string albumId, ImmichItemKind? kind, int count, CancellationToken cancellationToken = default);

    /// <summary>A thumbnail, a preview or the video of an item, to show it; null when the server has no such item or is not reached.</summary>
    Task<ImmichFile?> ShowAsync(string itemId, ImmichShown shown, string? range, CancellationToken cancellationToken = default);

    /// <summary>
    /// « Copier dans la médiathèque », in the background: an ordinary media of the library that no longer follows Immich (editors and above).
    /// <see cref="ILibraryCopies"/> tells how far it is.
    /// </summary>
    Task<ImmichLibraryStart> CopyAsync(string itemId, CancellationToken cancellationToken = default);
}

/// <summary>Whether the server was read.</summary>
public enum ImmichReach
{
    Ready,

    /// <summary>No server connected.</summary>
    NoServer,

    /// <summary>The key was refused: « À reconnecter ».</summary>
    Lost,

    /// <summary>The server did not answer.</summary>
    Down,
}

public enum ImmichItemKind
{
    Photo,
    Video,
}

/// <summary>What <see cref="IImmichAlbums.ShowAsync"/> gives.</summary>
public enum ImmichShown
{
    Thumbnail,
    Preview,
    Video,
}

/// <summary>An album: its cover is the id of an item.</summary>
public sealed record ImmichAlbum(string Id, string Name, int Items, DateTimeOffset ChangedAt, string? Cover);

public sealed record ImmichAlbumList(ImmichReach Reach, IReadOnlyList<ImmichAlbum> Albums);

/// <summary>A photo or a video of an album; <see cref="TakenAt"/> is the date the camera gave, in the place it was taken.</summary>
public sealed record ImmichItem(string Id, ImmichItemKind Kind, string FileName, int Width, int Height, DateTime TakenAt, TimeSpan Duration);

/// <summary>An album opened; <see cref="More"/> when it has more items of that kind than those given.</summary>
public sealed record ImmichAlbumPage(ImmichReach Reach, ImmichAlbum? Album, IReadOnlyList<ImmichItem> Items, bool More);

/// <summary>A file read from the server, to send as it is; <see cref="Range"/> is the answer to a part asked of a video.</summary>
public sealed record ImmichFile(Stream Content, string ContentType, long? Length, string? Range) : IAsyncDisposable
{
    public ValueTask DisposeAsync() => Content.DisposeAsync();
}

/// <summary>Whether a copy into the library started; <paramref name="Gone"/> when Immich no longer has the item.</summary>
public sealed record ImmichLibraryStart(ImmichReach Reach, bool Gone = false);
