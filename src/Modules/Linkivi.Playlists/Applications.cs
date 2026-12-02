using System.Text.Json;
using System.Text.Json.Serialization;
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

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    /// <summary>« image » or « video », the application that shows a media of this type.</summary>
    public static string Of(MediaType type) => type == MediaType.Video ? Video : Image;

    public static string Write(ContentSettings settings) => JsonSerializer.Serialize(settings, Json);

    /// <summary>The settings of an Image or Video content; null for another application.</summary>
    public static ContentSettings? Read(string application, string settings) =>
        application is Image or Video ? JsonSerializer.Deserialize<ContentSettings>(settings, Json) : null;

    /// <summary>The media an Image or Video content shows; null for another application.</summary>
    public static Guid? MediaOf(string application, string settings) => Read(application, settings)?.MediaId;

    /// <summary>The length of a video, to the second above.</summary>
    public static int LengthOf(double? seconds) =>
        Math.Clamp((int)Math.Ceiling(seconds ?? MinSeconds), MinSeconds, ImportLimits.MaxVideoSeconds);

    public static string Serialize(IReadOnlyList<PublishedItem> items) => JsonSerializer.Serialize(items, Json);

    public static IReadOnlyList<PublishedItem> Deserialize(string? content) =>
        content is null ? [] : JsonSerializer.Deserialize<List<PublishedItem>>(content, Json) ?? [];
}
