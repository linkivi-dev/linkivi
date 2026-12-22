using Linkivi.Immich.Contracts;

namespace Linkivi.Immich;

/// <summary>
/// The fake Immich of the tests and the demo (ADR 0039), without network: a host with « down » does not answer, with « old » is Immich 2.4; a key
/// that starts with « refuse » is refused, with « partial » lacks « asset.view » and « asset.download »; otherwise « Affichage Horizon »,
/// Immich 4.0.0, and the albums of <see cref="FakeImmichCatalog"/>.
/// </summary>
internal sealed class FakeImmichServer : IImmichServer
{
    /// <summary>The files to copy stop at their half, until set back to false.</summary>
    public bool Holds { get; set; }

    /// <summary>Immich stops answering in the middle of the files to copy.</summary>
    public bool Cuts { get; set; }

    public Task<Probe> ProbeAsync(Uri address, string key, CancellationToken cancellationToken) =>
        Task.FromResult<Probe>(
            Down(address) ? new Probe.Unreachable()
            : address.Host.Contains("old", StringComparison.OrdinalIgnoreCase) ? new Probe.TooOld("2.4.1")
            : Refused(key) ? new Probe.KeyRefused()
            : key.StartsWith("partial", StringComparison.Ordinal)
                ? new Probe.Reached("4.0.0", ["album.read", "asset.read", "user.read"], "Affichage Horizon", FakeImmichCatalog.Albums.Count)
            : new Probe.Reached("4.0.0", ["all"], "Affichage Horizon", FakeImmichCatalog.Albums.Count));

    public Task<Heard<IReadOnlyList<ImmichAlbum>>> AlbumsAsync(Uri address, string key, CancellationToken cancellationToken) =>
        Task.FromResult(Answer(address, key, FakeImmichCatalog.Albums));

    public Task<Heard<ImmichAlbum>> AlbumAsync(Uri address, string key, Guid albumId, CancellationToken cancellationToken) =>
        Task.FromResult(Answer(address, key, FakeImmichCatalog.Album(albumId)));

    public Task<Heard<IReadOnlyList<ImmichItem>>> ItemsAsync(
        Uri address, string key, Guid albumId, ImmichItemKind? kind, int size, CancellationToken cancellationToken) =>
        Task.FromResult(Answer<IReadOnlyList<ImmichItem>>(address, key,
            FakeImmichCatalog.Album(albumId) is null ? null : FakeImmichCatalog.Items(albumId).Where(i => kind is null || i.Kind == kind).Take(size).ToList()));

    public Task<Heard<ImmichItem>> ItemAsync(Uri address, string key, Guid itemId, CancellationToken cancellationToken) =>
        Task.FromResult(Answer(address, key, FakeImmichCatalog.Item(itemId)));

    public Task<Heard<ImmichFile>> FileAsync(Uri address, string key, Guid itemId, ImmichWanted wanted, string? range, CancellationToken cancellationToken)
    {
        var item = FakeImmichCatalog.Item(itemId);
        if (Answer(address, key, item).Hearing is not Hearing.Ok and var hearing)
        {
            return Task.FromResult(new Heard<ImmichFile>(hearing));
        }

        if (item!.Kind == ImmichItemKind.Video && wanted is ImmichWanted.Video or ImmichWanted.Original)
        {
            var video = FakeImmichCatalog.Video();
            var length = video.Length;
            return Task.FromResult(Heard<ImmichFile>.Of(new ImmichFile(wanted == ImmichWanted.Original ? Held(video) : video, "video/mp4", length, null)));
        }

        var picture = FakeImmichCatalog.Picture(item, wanted == ImmichWanted.Original ? ImmichWanted.Full : wanted);
        return Task.FromResult(wanted == ImmichWanted.Video
            ? new Heard<ImmichFile>(Hearing.Missing)
            : Heard<ImmichFile>.Of(new ImmichFile(wanted == ImmichWanted.Full ? Held(new MemoryStream(picture)) : new MemoryStream(picture), "image/jpeg", picture.Length, null)));
    }

    private HeldFile Held(Stream file)
    {
        using var whole = new MemoryStream();
        using (file)
        {
            file.CopyTo(whole);
        }

        return new HeldFile(whole.ToArray(), () => Holds, () => Cuts);
    }

    private static Heard<T> Answer<T>(Uri address, string key, T? value) =>
        Down(address) ? new Heard<T>(Hearing.Down)
        : Refused(key) ? new Heard<T>(Hearing.Refused)
        : value is null ? new Heard<T>(Hearing.Missing)
        : Heard<T>.Of(value);

    private static bool Down(Uri address) => address.Host.Contains("down", StringComparison.OrdinalIgnoreCase);

    private static bool Refused(string key) => key.StartsWith("refuse", StringComparison.Ordinal);
}
