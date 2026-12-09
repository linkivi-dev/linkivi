using Linkivi.Playlists.Contracts;

namespace Linkivi.Playlists.Compositions;

/// <summary>
/// The formats of a part of a scene (compositions.md, rule 2 bis): a narrow, half or wide column in landscape, a row in portrait. The
/// narrow one is the third of 1/3 + 2/3, which also serves the parts of Tiers (one pixel apart).
/// </summary>
public static class CompositionFormats
{
    public static readonly IReadOnlyList<(string Key, int W, int H)> Parts =
    [
        Part("col1", false, [1, 2], 0), Part("col2", false, [1, 1], 0), Part("col3", false, [2, 1], 0),
        Part("row1", true, [1, 2], 0), Part("row2", true, [1, 1], 0), Part("row3", true, [2, 1], 0),
    ];

    /// <summary>The part format of exactly this size, or null.</summary>
    public static string? PartKey(int w, int h) => Parts.FirstOrDefault(p => p.W == w && p.H == h).Key;

    /// <summary>The part format whose shape is closest to a part of this size (within 10 %), or null.</summary>
    public static string? NearestKey(int w, int h) =>
        Parts.Where(p => SceneParts.SameShape(p.W, p.H, w, h)).OrderBy(p => Math.Abs(((double)p.W / p.H) - ((double)w / h))).FirstOrDefault().Key;

    private static (string, int, int) Part(string key, bool portrait, int[] weights, int index)
    {
        var (w, h) = SceneParts.Size(portrait, weights, index);
        return (key, w, h);
    }
}
