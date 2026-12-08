using Linkivi.Modularity;

namespace Linkivi.Screens.Scenes;

/// <summary>How a scene splits the screen (scenes.md, rule 5): columns in landscape, rows in portrait.</summary>
public enum SceneLayout
{
    Full,
    ThirdTwoThirds,
    Halves,
    TwoThirdsThird,
    Thirds,
}

/// <summary>
/// A scene (scenes.md; ADR 0027): what a screen may show instead of a playlist, one playlist per part, and widgets set once for all
/// the screens that show it (rows of <see cref="Widgets.PlacedWidget"/> with its id). What a device shows changes with « Publier ».
/// </summary>
internal sealed class Scene : IOrganizationOwned
{
    public const int NameMaxLength = 60;

    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public required string Name { get; set; }

    public ScreenOrientation Orientation { get; set; }

    public SceneLayout Layout { get; set; }

    /// <summary>The playlist of each part, the first part first; null for a part left black.</summary>
    public Guid? Part1 { get; set; }

    public Guid? Part2 { get; set; }

    public Guid? Part3 { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>PostgreSQL's xmin: two people changing the same scene at once.</summary>
    public uint Version { get; set; }

    /// <summary>The playlist of each part, as many as the layout has parts.</summary>
    public IReadOnlyList<Guid?> Parts => new[] { Part1, Part2, Part3 }.Take(SceneRules.PartsOf(Layout)).ToList();

    /// <summary>Gives the parts their playlists, in order; those beyond the layout are forgotten (rule 7).</summary>
    public void SetParts(IReadOnlyList<Guid?> parts)
    {
        var count = SceneRules.PartsOf(Layout);
        Guid? At(int index) => index < count && index < parts.Count ? parts[index] : null;
        (Part1, Part2, Part3) = (At(0), At(1), At(2));
    }
}
