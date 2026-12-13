using Linkivi.Canva.Contracts;

namespace Linkivi.Playlists.Pages;

/// <summary>The shape and type of a Canva design in the add window (applications.md, rule 88).</summary>
internal static class CanvaShapes
{
    /// <summary>
    /// The warning of a design whose shape is not that of the screens of the list: a portrait or square design on landscape screens, a
    /// landscape or square one on portrait screens; none when the screens have both shapes or the shape is unknown.
    /// </summary>
    public static string? Warning(CanvaDesign design, PreviewFormats screens)
    {
        ArgumentNullException.ThrowIfNull(design);
        if (screens == PreviewFormats.Both || design.Width <= 0 || design.Height <= 0)
        {
            return null;
        }

        var shape = ShapeKey(design);
        return (screens, shape) switch
        {
            (PreviewFormats.Landscape, "ShapePortrait") => "WarnPortrait",
            (PreviewFormats.Portrait, "ShapeLandscape") => "WarnLandscape",
            (_, "ShapeSquare") => "WarnSquare",
            _ => null,
        };
    }

    /// <summary>« ShapeLandscape », « ShapePortrait » or « ShapeSquare »: square within 5 %.</summary>
    public static string ShapeKey(CanvaDesign design)
    {
        ArgumentNullException.ThrowIfNull(design);
        var ratio = design.Height <= 0 ? 16d / 9 : (double)design.Width / design.Height;
        return ratio > 1.05 ? "ShapeLandscape" : ratio < 0.95 ? "ShapePortrait" : "ShapeSquare";
    }

    /// <summary>The value of the type filter: « presentation », « video » or « other ».</summary>
    public static string KindKey(CanvaDesignKind kind) => kind switch
    {
        CanvaDesignKind.Presentation => "presentation",
        CanvaDesignKind.Video => "video",
        _ => "other",
    };

    public static string KindLabel(CanvaDesignKind kind) => kind switch
    {
        CanvaDesignKind.Presentation => "KindPresentation",
        CanvaDesignKind.Video => "KindVideo",
        _ => "KindOther",
    };
}
