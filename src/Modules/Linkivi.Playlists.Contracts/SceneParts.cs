namespace Linkivi.Playlists.Contracts;

/// <summary>
/// The size in pixels of a part of a scene (scenes.md, rule 15; compositions.md, rule 2 bis): the long side of the scene is 1920, the short
/// side 1080, the parts share the long side between the dark lines of 4 px. Two pages have the same shape when their proportions differ by
/// 10 % at most.
/// </summary>
public static class SceneParts
{
    public const int LongSide = 1920;

    public const int ShortSide = 1080;

    public const int Line = 4;

    /// <summary>The tolerance under which a page fills its box without bands (rule 2 quater).</summary>
    public const double Tolerance = 0.10;

    /// <summary>The part <paramref name="index"/> (from 0) of a scene whose parts have <paramref name="weights"/>.</summary>
    public static (int W, int H) Size(bool portrait, IReadOnlyList<int> weights, int index)
    {
        var inner = LongSide - (Line * (weights.Count - 1));
        var total = weights.Sum();
        var length = (int)Math.Round((double)inner * weights[index] / total, MidpointRounding.AwayFromZero);
        return portrait ? (ShortSide, length) : (length, ShortSide);
    }

    public static bool SameShape(int w, int h, int otherW, int otherH)
    {
        if (w <= 0 || h <= 0 || otherW <= 0 || otherH <= 0)
        {
            return false;
        }

        var ratio = (double)w / h / ((double)otherW / otherH);
        return Math.Abs(ratio - 1) <= Tolerance + 1e-9;
    }
}
