using System.Net;
using System.Text.Json;
using Linkivi.Immich.Contracts;

namespace Linkivi.Immich;

/// <summary>The real Immich servers, through the guarded calls of <see cref="ImmichHttp"/> (ADR 0039).</summary>
internal sealed class WebImmichServer(ImmichHttp http) : IImmichServer
{
    public async Task<Probe> ProbeAsync(Uri address, string key, CancellationToken cancellationToken)
    {
        var (status, version) = await http.JsonAsync(address, "server/version", null, null, cancellationToken).ConfigureAwait(false);
        if (status != HttpStatusCode.OK || version is not { } v || !v.TryGetProperty("major", out var majorValue) || !majorValue.TryGetInt32(out var major))
        {
            return new Probe.Unreachable();
        }

        var shown = $"{major}.{Number(v, "minor")}.{Number(v, "patch")}";
        if (major < IImmichServer.OldestMajor)
        {
            return new Probe.TooOld(shown);
        }

        var (keyStatus, me) = await http.JsonAsync(address, "api-keys/me", key, null, cancellationToken).ConfigureAwait(false);
        if (keyStatus == HttpStatusCode.Unauthorized)
        {
            return new Probe.KeyRefused();
        }

        if (keyStatus != HttpStatusCode.OK || me is not { } apiKey || !apiKey.TryGetProperty("permissions", out var permissions) || permissions.ValueKind != JsonValueKind.Array)
        {
            return new Probe.Unreachable();
        }

        var rights = permissions.EnumerateArray().Where(p => p.ValueKind == JsonValueKind.String).Select(p => p.GetString()!).ToList();
        var (_, user) = await http.JsonAsync(address, "users/me", key, null, cancellationToken).ConfigureAwait(false);
        var (_, albums) = await http.JsonAsync(address, "albums", key, null, cancellationToken).ConfigureAwait(false);
        var name = user is { } u && u.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() ?? "" : "";
        return new Probe.Reached(shown, rights, name, albums is { ValueKind: JsonValueKind.Array } list ? list.GetArrayLength() : 0);
    }

    public async Task<Heard<IReadOnlyList<ImmichAlbum>>> AlbumsAsync(Uri address, string key, CancellationToken cancellationToken)
    {
        var (status, document) = await http.JsonAsync(address, "albums", key, null, cancellationToken).ConfigureAwait(false);
        return Read<IReadOnlyList<ImmichAlbum>>(status, document is { ValueKind: JsonValueKind.Array } list
            ? list.EnumerateArray().Select(ImmichJson.Album).OfType<ImmichAlbum>().ToList()
            : null);
    }

    public async Task<Heard<ImmichAlbum>> AlbumAsync(Uri address, string key, Guid albumId, CancellationToken cancellationToken)
    {
        var (status, document) = await http.JsonAsync(address, $"albums/{albumId:D}", key, null, cancellationToken).ConfigureAwait(false);
        return Read(status, document is { ValueKind: JsonValueKind.Object } album ? ImmichJson.Album(album) : null);
    }

    public async Task<Heard<IReadOnlyList<ImmichItem>>> ItemsAsync(
        Uri address, string key, Guid albumId, ImmichItemKind? kind, int size, CancellationToken cancellationToken)
    {
        var body = new Dictionary<string, object> { ["albumIds"] = new[] { albumId }, ["page"] = 1, ["size"] = Math.Clamp(size, 1, 1000), ["order"] = "desc" };
        if (kind is { } only)
        {
            body["type"] = only == ImmichItemKind.Video ? "VIDEO" : "IMAGE";
        }

        var (status, document) = await http.JsonAsync(address, "search/metadata", key, body, cancellationToken).ConfigureAwait(false);
        return Read(status, document is { } answer ? ImmichJson.Items(answer) : null);
    }

    public async Task<Heard<ImmichItem>> ItemAsync(Uri address, string key, Guid itemId, CancellationToken cancellationToken)
    {
        var (status, document) = await http.JsonAsync(address, $"assets/{itemId:D}", key, null, cancellationToken).ConfigureAwait(false);
        return Read(status, document is { ValueKind: JsonValueKind.Object } asset ? ImmichJson.Item(asset) : null);
    }

    public async Task<Heard<ImmichFile>> FileAsync(Uri address, string key, Guid itemId, ImmichWanted wanted, string? range, CancellationToken cancellationToken)
    {
        var path = wanted switch
        {
            ImmichWanted.Thumbnail => $"assets/{itemId:D}/thumbnail?size=thumbnail",
            ImmichWanted.Preview => $"assets/{itemId:D}/thumbnail?size=preview",
            ImmichWanted.Full => $"assets/{itemId:D}/thumbnail?size=fullsize",
            ImmichWanted.Video => $"assets/{itemId:D}/video/playback",
            _ => $"assets/{itemId:D}/original",
        };
        var response = await http.FileAsync(address, path, key, wanted == ImmichWanted.Video ? range : null, cancellationToken).ConfigureAwait(false);
        if (response is not null && ToOriginal(wanted, response.StatusCode))
        {
            response.Dispose();
            response = await http.FileAsync(address, $"assets/{itemId:D}/original", key, null, cancellationToken).ConfigureAwait(false);
        }

        if (response is null)
        {
            return new Heard<ImmichFile>(Hearing.Down);
        }

        var type = response.Content.Headers.ContentType?.MediaType ?? "";
        var expected = wanted is ImmichWanted.Video ? "video/" : wanted is ImmichWanted.Original ? "" : "image/";
        if (!response.IsSuccessStatusCode || !type.StartsWith(expected, StringComparison.OrdinalIgnoreCase) || type.Length == 0)
        {
            var hearing = HearingOf(response.StatusCode);
            response.Dispose();
            return new Heard<ImmichFile>(hearing);
        }

        var content = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        return Heard<ImmichFile>.Of(new ImmichFile(new Owned(content, response), type, response.Content.Headers.ContentLength,
            response.StatusCode == HttpStatusCode.PartialContent ? response.Content.Headers.ContentRange?.ToString() : null));
    }

    /// <summary>
    /// Immich makes no large picture of a photo that browsers already show (« fullsize » off, its default): it sends the original instead, by a
    /// redirection, which Linkivi never follows (ADR 0039). The original of the same item is then asked for, on the same server.
    /// </summary>
    internal static bool ToOriginal(ImmichWanted wanted, HttpStatusCode status) =>
        wanted == ImmichWanted.Full && (int)status is >= 300 and < 400;

    private static Heard<T> Read<T>(HttpStatusCode? status, T? value) =>
        status == HttpStatusCode.OK && value is not null ? Heard<T>.Of(value) : new Heard<T>(HearingOf(status));

    private static Hearing HearingOf(HttpStatusCode? status) => status switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => Hearing.Refused,
        HttpStatusCode.NotFound or HttpStatusCode.BadRequest => Hearing.Missing,
        _ => Hearing.Down,
    };

    private static int Number(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.TryGetInt32(out var number) ? number : 0;

    /// <summary>The body of an answer, which closes the answer with it.</summary>
    private sealed class Owned(Stream inner, HttpResponseMessage response) : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => inner.ReadAsync(buffer, cancellationToken);

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            inner.ReadAsync(buffer, offset, count, cancellationToken);

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
                response.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
