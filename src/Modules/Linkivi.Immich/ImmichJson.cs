using System.Globalization;
using System.Text.Json;
using Linkivi.Immich.Contracts;

namespace Linkivi.Immich;

/// <summary>Reads the albums and the items of Immich 3 and 4 (ADR 0039): the fields the two versions share, nothing else.</summary>
internal static class ImmichJson
{
    /// <summary>An album; it changed when it was renamed or when an item was added or removed, whichever is the latest.</summary>
    public static ImmichAlbum? Album(JsonElement album)
    {
        if (Text(album, "id") is not { Length: > 0 } id)
        {
            return null;
        }

        var updated = Date(album, "updatedAt") ?? DateTimeOffset.MinValue;
        var changed = Date(album, "lastModifiedAssetTimestamp") is { } item && item > updated ? item : updated;
        return new ImmichAlbum(id, Text(album, "albumName") ?? "", Number(album, "assetCount"), changed, Text(album, "albumThumbnailAssetId"));
    }

    /// <summary>An item; null for what is neither a photo nor a video.</summary>
    public static ImmichItem? Item(JsonElement asset)
    {
        var kind = Text(asset, "type") switch
        {
            "IMAGE" => ImmichItemKind.Photo,
            "VIDEO" => ImmichItemKind.Video,
            _ => (ImmichItemKind?)null,
        };
        if (kind is null || Text(asset, "id") is not { Length: > 0 } id)
        {
            return null;
        }

        var exif = asset.TryGetProperty("exifInfo", out var e) && e.ValueKind == JsonValueKind.Object ? e : default;
        var width = Number(asset, "width") is > 0 and var w ? w : exif.ValueKind == JsonValueKind.Object ? Number(exif, "exifImageWidth") : 0;
        var height = Number(asset, "height") is > 0 and var h ? h : exif.ValueKind == JsonValueKind.Object ? Number(exif, "exifImageHeight") : 0;
        var taken = Date(asset, "localDateTime") ?? Date(asset, "fileCreatedAt") ?? DateTimeOffset.MinValue;
        return new ImmichItem(id, kind.Value, Text(asset, "originalFileName") ?? "", width, height, taken.DateTime, Duration(Text(asset, "duration")));
    }

    /// <summary>The items of an answer of <c>search/metadata</c>.</summary>
    public static IReadOnlyList<ImmichItem>? Items(JsonElement answer) =>
        answer.TryGetProperty("assets", out var assets) && assets.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array
            ? items.EnumerateArray().Select(Item).OfType<ImmichItem>().ToList()
            : null;

    /// <summary>« 0:01:05.250000 »; zero for a photo or what does not read.</summary>
    public static TimeSpan Duration(string? text) =>
        TimeSpan.TryParse(text, CultureInfo.InvariantCulture, out var duration) && duration > TimeSpan.Zero ? duration : TimeSpan.Zero;

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static int Number(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : 0;

    private static DateTimeOffset? Date(JsonElement element, string name) =>
        DateTimeOffset.TryParse(Text(element, name), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date) ? date : null;
}
