using System.Text.Json;
using System.Text.Json.Serialization;
using Linkivi.Media.Contracts;
using Linkivi.Playlists.Contracts;

namespace Linkivi.Screens.Scenes;

/// <summary>
/// A scene as « Publier » freezes it on a screen (ADR 0027): its layout, the playlist of each part, the fixed media of each part (null when
/// none has one) and its widgets in the player's JSON (empty without any).
/// </summary>
public sealed record FrozenScene(Guid Id, SceneLayout Layout, IReadOnlyList<Guid?> Parts, string Widgets, IReadOnlyList<FixedMedia?>? Fixed = null)
{
    /// <summary>The media of the fixed parts: the image or video, or those of the composition.</summary>
    public IEnumerable<Guid> Media => Fixed?.OfType<FixedMedia>().SelectMany(f => f.Composition ? f.Media ?? [] : [f.Id]) ?? [];
}

/// <summary>
/// What a part shows all the time (scenes.md, rule 7 bis): a media, and whether it is a video, or a composition of the library with its page
/// and media as « Publier » froze them.
/// </summary>
public sealed record FixedMedia(Guid Id, bool Video)
{
    public bool Composition { get; init; }

    public string? Page { get; init; }

    public IReadOnlyList<Guid>? Media { get; init; }
}

/// <summary>The layouts of the scenes (scenes.md, rules 5 to 7, 15).</summary>
internal static class SceneRules
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static readonly IReadOnlyList<SceneLayout> Layouts = Enum.GetValues<SceneLayout>();

    /// <summary>The share of each part: 1 or 2 thirds, or halves.</summary>
    public static IReadOnlyList<int> Weights(SceneLayout layout) => layout switch
    {
        SceneLayout.ThirdTwoThirds => [1, 2],
        SceneLayout.Halves => [1, 1],
        SceneLayout.TwoThirdsThird => [2, 1],
        SceneLayout.Thirds => [1, 1, 1],
        _ => [1],
    };

    public static int PartsOf(SceneLayout layout) => Weights(layout).Count;

    /// <summary>How long a fixed media lasts before it starts again: it never changes, the loop only keeps it alive; a video loops meanwhile (rule 7 bis).</summary>
    public const int FixedSeconds = 3600;

    /// <summary>« media:{id} », a fixed media as the part chooser and the window's previews name it (rule 7 bis).</summary>
    public const string MediaPrefix = "media:";

    /// <summary>« composition:{id} », a fixed composition as the part chooser and the window's previews name it.</summary>
    public const string CompositionPrefix = "composition:";

    /// <summary>A fixed media as a content: shown whole on its blurred background, without sound (rules 7 bis and 15).</summary>
    public static PublishedContent FixedContent(MediaSummary media) => FixedContent(new FixedMedia(media.Id, media.Type == MediaType.Video))!;

    /// <summary>A fixed media or a frozen composition as a content; nothing for a composition without its page.</summary>
    public static PublishedContent? FixedContent(FixedMedia media) =>
        media.Composition
            ? media.Page is { } page ? new(PublishedContent.Composition, FixedSeconds, null, ContentLook.Default) { Page = page, Media = media.Media ?? [] } : null
            : new(media.Video ? PublishedContent.Video : PublishedContent.Image, FixedSeconds, media.Id, ContentLook.Default);

    /// <summary>A new scene: halves (rule 6).</summary>
    public const SceneLayout Default = SceneLayout.Halves;

    public static string Write(IReadOnlyList<FrozenScene> scenes) => scenes.Count == 0 ? "" : JsonSerializer.Serialize(scenes, Json);

    public static IReadOnlyList<FrozenScene> Read(string? published) =>
        string.IsNullOrEmpty(published) ? [] : JsonSerializer.Deserialize<List<FrozenScene>>(published, Json) ?? [];

    /// <summary>« columns » for a landscape scene, « rows » for a portrait one: how the player lays the parts.</summary>
    public static string Split(ScreenOrientation orientation) => orientation == ScreenOrientation.Portrait ? "rows" : "columns";
}
