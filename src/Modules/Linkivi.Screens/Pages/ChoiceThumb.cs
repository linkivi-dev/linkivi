using Linkivi.Screens.Scenes;

namespace Linkivi.Screens.Pages;

/// <summary>The pictures of a chooser drawn by Linkivi (select-rich, interface.md, rule 13), as app.js reads them on each option.</summary>
internal static class ChoiceThumb
{
    /// <summary>The thumbnail of an image or a video; null without media, which app.js draws as an empty frame.</summary>
    public static string? Media(Guid? id) => id is { } media ? $"/media/{media}/thumbnail" : null;

    /// <summary>The share of each part of a scene, such as « 1,2 ».</summary>
    public static string Weights(SceneLayout layout) => string.Join(',', SceneRules.Weights(layout));

    /// <summary>The thumbnail of each part, separated by spaces, « - » for a part without picture.</summary>
    public static string Parts(IReadOnlyList<Guid?> covers) => string.Join(' ', covers.Select(c => Media(c) ?? "-"));
}
