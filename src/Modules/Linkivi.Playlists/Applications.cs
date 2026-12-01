using System.Text.Json;
using Linkivi.Media.Contracts;

namespace Linkivi.Playlists;

/// <summary>The applications a content can be: Image and Video, each showing a media of the library (spec applications.md).</summary>
internal static class Applications
{
    public const string Image = Contracts.PublishedContent.Image;

    public const string Video = Contracts.PublishedContent.Video;

    public const int MinSeconds = 1;

    /// <summary>The longest content, except a video, which may last as long as it is (rule 2).</summary>
    public const int MaxSeconds = 60 * 60;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>« image » or « video », the application that shows a media of this type.</summary>
    public static string Of(MediaType type) => type == MediaType.Video ? Video : Image;

    public static string MediaSettings(Guid mediaId) => JsonSerializer.Serialize(new MediaSettingsJson(mediaId), Json);

    /// <summary>The media an Image or Video content shows; null for another application.</summary>
    public static Guid? MediaOf(string application, string settings) =>
        application is Image or Video ? JsonSerializer.Deserialize<MediaSettingsJson>(settings, Json)?.MediaId : null;

    /// <summary>The whole video, to the second above (decision 9 of the maquette listes-applications-videos).</summary>
    public static int SecondsOf(MediaSummary video) =>
        Math.Clamp((int)Math.Ceiling(video.Duration ?? MinSeconds), MinSeconds, ImportLimits.MaxVideoSeconds);

    public static string Serialize(IReadOnlyList<PublishedItem> items) => JsonSerializer.Serialize(items, Json);

    public static IReadOnlyList<PublishedItem> Deserialize(string? content) =>
        content is null ? [] : JsonSerializer.Deserialize<List<PublishedItem>>(content, Json) ?? [];

    private sealed record MediaSettingsJson(Guid MediaId);
}
