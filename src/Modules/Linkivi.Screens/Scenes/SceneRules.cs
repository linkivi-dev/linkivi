using System.Text.Json;
using System.Text.Json.Serialization;

namespace Linkivi.Screens.Scenes;

/// <summary>
/// A scene as « Publier » freezes it on a screen (ADR 0027): its layout, the playlist of each part and its widgets in the player's JSON
/// (empty without any).
/// </summary>
public sealed record FrozenScene(Guid Id, SceneLayout Layout, IReadOnlyList<Guid?> Parts, string Widgets);

/// <summary>The layouts of the scenes (scenes.md, rules 5 to 7, 15).</summary>
internal static class SceneRules
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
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

    /// <summary>« Plein » alone without the Découpage d'écran application (rule 5).</summary>
    public static IReadOnlyList<SceneLayout> Offered(bool split) => split ? Layouts : [SceneLayout.Full];

    /// <summary>A new scene: halves when the screen can be split, full otherwise (rule 6).</summary>
    public static SceneLayout Default(bool split) => split ? SceneLayout.Halves : SceneLayout.Full;

    public static string Write(IReadOnlyList<FrozenScene> scenes) => scenes.Count == 0 ? "" : JsonSerializer.Serialize(scenes, Json);

    public static IReadOnlyList<FrozenScene> Read(string? published) =>
        string.IsNullOrEmpty(published) ? [] : JsonSerializer.Deserialize<List<FrozenScene>>(published, Json) ?? [];

    /// <summary>« columns » for a landscape scene, « rows » for a portrait one: how the player lays the parts.</summary>
    public static string Split(ScreenOrientation orientation) => orientation == ScreenOrientation.Portrait ? "rows" : "columns";
}
