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

    /// <summary>The key of a part's name: Gauche, Centre, Droite in landscape; Haut, Milieu, Bas in portrait (rule 5).</summary>
    public static string PartName(ScreenOrientation orientation, SceneLayout layout, int index)
    {
        var last = PartsOf(layout) - 1;
        var where = index == 0 ? (last == 0 ? "Whole" : "First") : index == last ? "Last" : "Middle";
        return where == "Whole" ? "PartWhole" : $"Part{(orientation == ScreenOrientation.Portrait ? "Row" : "Column")}{where}";
    }

    /// <summary>The size of a part in pixels, on a Full HD picture (rule 8): 1/3 of 1920 is 640, 2/3 is 1280, a half 960.</summary>
    public static (int Width, int Height) PartSize(ScreenOrientation orientation, SceneLayout layout, int index)
    {
        var (width, height) = orientation == ScreenOrientation.Portrait ? (1080, 1920) : (1920, 1080);
        var weights = Weights(layout);
        var along = orientation == ScreenOrientation.Portrait ? height : width;
        var share = along * weights[index] / weights.Sum();
        return orientation == ScreenOrientation.Portrait ? (width, share) : (share, height);
    }

    public static string Write(IReadOnlyList<FrozenScene> scenes) => scenes.Count == 0 ? "" : JsonSerializer.Serialize(scenes, Json);

    public static IReadOnlyList<FrozenScene> Read(string? published) =>
        string.IsNullOrEmpty(published) ? [] : JsonSerializer.Deserialize<List<FrozenScene>>(published, Json) ?? [];

    /// <summary>« columns » for a landscape scene, « rows » for a portrait one: how the player lays the parts.</summary>
    public static string Split(ScreenOrientation orientation) => orientation == ScreenOrientation.Portrait ? "rows" : "columns";
}
