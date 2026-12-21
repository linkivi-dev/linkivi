using Linkivi.Immich.Contracts;

namespace Linkivi.Immich;

/// <summary>What a server answered to the try of « Tester » and « Connecter » (ADR 0039).</summary>
internal abstract record Probe
{
    /// <summary>No answer, a certificate not valid, or not an Immich server.</summary>
    public sealed record Unreachable : Probe;

    /// <summary>Immich before version 3.</summary>
    public sealed record TooOld(string Version) : Probe;

    /// <summary>Immich refused the key.</summary>
    public sealed record KeyRefused : Probe;

    /// <summary>The key works: its rights (« all » for every one), the Immich account, and its albums.</summary>
    public sealed record Reached(string Version, IReadOnlyList<string> Rights, string UserName, int Albums) : Probe;
}

/// <summary>The Immich servers, real (<see cref="WebImmichServer"/>) or fake (<see cref="FakeImmichServer"/>).</summary>
internal interface IImmichServer
{
    /// <summary>The oldest major version Linkivi reads (rule 105).</summary>
    const int OldestMajor = 3;

    /// <summary>Tries an address already checked by <see cref="ImmichAddress"/>, with a key.</summary>
    Task<Probe> ProbeAsync(Uri address, string key, CancellationToken cancellationToken);

    /// <summary>The albums the key sees, its own and those shared with it (<c>GET /api/albums</c>).</summary>
    Task<Heard<IReadOnlyList<ImmichAlbum>>> AlbumsAsync(Uri address, string key, CancellationToken cancellationToken);

    /// <summary>One album (<c>GET /api/albums/{id}</c>).</summary>
    Task<Heard<ImmichAlbum>> AlbumAsync(Uri address, string key, Guid albumId, CancellationToken cancellationToken);

    /// <summary>The <paramref name="size"/> most recent items of an album, of one kind or both (<c>POST /api/search/metadata</c>).</summary>
    Task<Heard<IReadOnlyList<ImmichItem>>> ItemsAsync(Uri address, string key, Guid albumId, ImmichItemKind? kind, int size, CancellationToken cancellationToken);

    /// <summary>One item (<c>GET /api/assets/{id}</c>).</summary>
    Task<Heard<ImmichItem>> ItemAsync(Uri address, string key, Guid itemId, CancellationToken cancellationToken);

    /// <summary>A file of an item, to be read once; <paramref name="range"/> is passed on for a video.</summary>
    Task<Heard<ImmichFile>> FileAsync(Uri address, string key, Guid itemId, ImmichWanted wanted, string? range, CancellationToken cancellationToken);
}

/// <summary>The files of an item: the three Immich makes, the video in a format the browsers play, the file as it was sent to Immich.</summary>
internal enum ImmichWanted
{
    Thumbnail,
    Preview,
    Full,
    Video,
    Original,
}

/// <summary>How the server answered a reading.</summary>
internal enum Hearing
{
    Ok,

    /// <summary>401 or 403: the key no longer works.</summary>
    Refused,

    /// <summary>400 or 404: no such album or item for this key.</summary>
    Missing,

    /// <summary>No answer, or not what Immich answers.</summary>
    Down,
}

internal sealed record Heard<T>(Hearing Hearing, T? Value = default)
{
    public static Heard<T> Of(T value) => new(Hearing.Ok, value);
}
