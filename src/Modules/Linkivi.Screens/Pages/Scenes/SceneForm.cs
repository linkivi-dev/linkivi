using Linkivi.Screens.Scenes;

namespace Linkivi.Screens.Pages.Scenes;

/// <summary>A scene as its window shows it: as saved, or as posted when refused; <see cref="Id"/> is null for a new one.</summary>
public sealed record SceneForm(Guid? Id, string Name, ScreenOrientation Orientation, SceneLayout Layout, IReadOnlyList<Guid?> Parts, uint Version)
{
    /// <summary>What each part's playlist would show if published now.</summary>
    public IReadOnlyList<IReadOnlyList<Linkivi.Playlists.Contracts.PublishedContent>> Previews { get; init; } = [];

    /// <summary>The fixed media of each part, in place of its playlist (rule 7 bis).</summary>
    public IReadOnlyList<Guid?> Fixed { get; init; } = [];

    /// <summary>The compositions of each part's playlist whose shape is not the part's (compositions.md, rule 2 quater).</summary>
    public IReadOnlyList<IReadOnlyList<Linkivi.Playlists.Contracts.CompositionShape>> Odd { get; init; } = [];

    /// <summary>« + Créer une composition » is offered in its parts (rule 2 ter): the scene is saved and the Composition application on.</summary>
    public bool CanCompose { get; init; }

    /// <summary>The playlist of the part, from 0; null when none.</summary>
    public Guid? Part(int index) => index < Parts.Count ? Parts[index] : null;

    /// <summary>The fixed media of the part, from 0; null when none.</summary>
    public Guid? FixedAt(int index) => index < Fixed.Count ? Fixed[index] : null;

    public static SceneForm Of(SceneDetails scene) =>
        new(scene.Id, scene.Name, scene.Orientation, scene.Layout, scene.Parts, scene.Version)
        {
            Fixed = scene.Fixed,
            Previews = scene.Previews,
        };
}
