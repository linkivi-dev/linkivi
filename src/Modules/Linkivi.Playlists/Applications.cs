using System.Text.Json;

namespace Linkivi.Playlists;

/// <summary>The applications a content can be. Image only in the vertical slice (spec applications.md).</summary>
internal static class Applications
{
    public const string Image = Contracts.PublishedContent.Image;

    public const int MinSeconds = 1;

    public const int MaxSeconds = 60 * 60;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string ImageSettings(Guid mediaId) => JsonSerializer.Serialize(new ImageSettingsJson(mediaId), Json);

    /// <summary>The media an image content shows; null for another application.</summary>
    public static Guid? MediaOf(string application, string settings) =>
        application == Image ? JsonSerializer.Deserialize<ImageSettingsJson>(settings, Json)?.MediaId : null;

    public static string Serialize(IReadOnlyList<PublishedItem> items) => JsonSerializer.Serialize(items, Json);

    public static IReadOnlyList<PublishedItem> Deserialize(string? content) =>
        content is null ? [] : JsonSerializer.Deserialize<List<PublishedItem>>(content, Json) ?? [];

    private sealed record ImageSettingsJson(Guid MediaId);
}
