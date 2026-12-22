namespace Linkivi.Ui;

/// <summary>
/// The proportions of a media for its preview stage (medias.md, rule 13 bis): the stage takes them and fits in the preview area, so that the
/// media is always seen whole.
/// </summary>
public static class StageShape
{
    /// <summary>The style of the stage; empty when the size is not known, and the stage stays 16:9.</summary>
    public static string Style(int width, int height) => width > 0 && height > 0
        ? FormattableString.Invariant($"--ar: {width} / {height}; --arn: {(double)width / height:0.#####};")
        : "";
}
