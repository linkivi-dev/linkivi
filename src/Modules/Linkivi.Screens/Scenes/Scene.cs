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
/// A scene (scenes.md; ADR 0027): what a screen may show instead of a playlist, one playlist or one fixed media per part, and widgets set once
/// for all the screens that show it (rows of <see cref="Widgets.PlacedWidget"/> with its id). What a device shows changes with « Publier ».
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

    /// <summary>The media a part shows all the time instead of a playlist (rule 7 bis); null for a part with a playlist or left black.</summary>
    public Guid? Fixed1 { get; set; }

    public Guid? Fixed2 { get; set; }

    public Guid? Fixed3 { get; set; }

    /// <summary>Whether the fixed media of the part is a video, read when the scene is saved: a screen reads it without the library.</summary>
    public bool FixedVideo1 { get; set; }

    public bool FixedVideo2 { get; set; }

    public bool FixedVideo3 { get; set; }

    /// <summary>Whether the fixed content of the part is a composition of the library rather than a media.</summary>
    public bool FixedComposition1 { get; set; }

    public bool FixedComposition2 { get; set; }

    public bool FixedComposition3 { get; set; }

    /// <summary>The fixed media of each part with its kind, as « Publier » freezes them.</summary>
    public IReadOnlyList<FixedMedia?> FixedMedia =>
        new[] { (Fixed1, FixedVideo1, FixedComposition1), (Fixed2, FixedVideo2, FixedComposition2), (Fixed3, FixedVideo3, FixedComposition3) }
            .Take(SceneRules.PartsOf(Layout))
            .Select(f => f.Item1 is { } id ? new FixedMedia(id, f.Item2) { Composition = f.Item3 } : null).ToList();

    /// <summary>Marks which fixed contents are videos, and which are compositions.</summary>
    public void SetKinds(Func<Guid, bool> isVideo, Func<Guid, bool> isComposition)
    {
        (FixedVideo1, FixedVideo2, FixedVideo3) = (Fixed1 is { } a && isVideo(a), Fixed2 is { } b && isVideo(b), Fixed3 is { } c && isVideo(c));
        (FixedComposition1, FixedComposition2, FixedComposition3) = (Fixed1 is { } d && isComposition(d), Fixed2 is { } e && isComposition(e), Fixed3 is { } f && isComposition(f));
    }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>PostgreSQL's xmin: two people changing the same scene at once.</summary>
    public uint Version { get; set; }

    /// <summary>The playlist of each part, as many as the layout has parts.</summary>
    public IReadOnlyList<Guid?> Parts => new[] { Part1, Part2, Part3 }.Take(SceneRules.PartsOf(Layout)).ToList();

    /// <summary>The fixed media of each part, as many as the layout has parts.</summary>
    public IReadOnlyList<Guid?> Fixed => new[] { Fixed1, Fixed2, Fixed3 }.Take(SceneRules.PartsOf(Layout)).ToList();

    /// <summary>
    /// Gives the parts their playlists or fixed media, in order; a fixed media takes the place of the playlist; those beyond the layout are
    /// forgotten (rules 7 and 7 bis).
    /// </summary>
    public void SetParts(IReadOnlyList<Guid?> parts, IReadOnlyList<Guid?>? media = null)
    {
        var count = SceneRules.PartsOf(Layout);
        Guid? Fix(int index) => index < count && media is not null && index < media.Count ? media[index] : null;
        Guid? At(int index) => index < count && index < parts.Count && Fix(index) is null ? parts[index] : null;
        (Part1, Part2, Part3) = (At(0), At(1), At(2));
        (Fixed1, Fixed2, Fixed3) = (Fix(0), Fix(1), Fix(2));
    }
}
