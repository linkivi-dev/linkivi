using System.Text.Json;
using System.Text.Json.Serialization;
using Linkivi.Media.Contracts;
using Linkivi.Playlists.Compositions;

namespace Linkivi.Playlists;

/// <summary>The applications a content can be: Image and Video, each showing a media of the library (spec applications.md), and Composition (compositions.md).</summary>
internal static class Applications
{
    public const string Image = Contracts.PublishedContent.Image;

    public const string Video = Contracts.PublishedContent.Video;

    public const string Composition = Contracts.PublishedContent.Composition;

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

    /// <summary>The settings of a Composition content; null for another application.</summary>
    public static CompositionSettings? ReadComposition(string application, string settings) =>
        application == Composition ? JsonSerializer.Deserialize<CompositionSettings>(settings, Json) : null;

    /// <summary>The composition of the library a Composition content uses; null for another application.</summary>
    public static Guid? CompositionOf(string application, string settings) => ReadComposition(application, settings)?.CompositionId;

    public static string Write(CompositionSettings settings) => JsonSerializer.Serialize(settings, Json);

    public static string Write(CompositionDocument document) => JsonSerializer.Serialize(document, Json);

    public static CompositionDocument ReadDocument(string json) => JsonSerializer.Deserialize<CompositionDocument>(json, Json) ?? new();

    /// <summary>Every media a content shows: the one of an Image or Video, those of a composition (compositions.md, rule 26).</summary>
    public static IEnumerable<Guid> MediaUsedBy(string application, string settings) =>
        application == Composition
            ? ReadComposition(application, settings)?.Doc.Media() ?? []
            : MediaOf(application, settings) is { } media ? [media] : [];

    /// <summary>The length of a video, to the second above.</summary>
    public static int LengthOf(double? seconds) =>
        Math.Clamp((int)Math.Ceiling(seconds ?? MinSeconds), MinSeconds, ImportLimits.MaxVideoSeconds);

    public static string Serialize(IReadOnlyList<PublishedItem> items) => JsonSerializer.Serialize(items, Json);

    public static IReadOnlyList<PublishedItem> Deserialize(string? content) =>
        content is null ? [] : JsonSerializer.Deserialize<List<PublishedItem>>(content, Json) ?? [];
}
