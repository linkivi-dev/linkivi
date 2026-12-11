using Linkivi.Playlists.Contracts;

namespace Linkivi.Screens.Scenes;

/// <summary>
/// A scene on the Scènes page (scenes.md, rule 3): its layout, the playlist of each part (null when none), its widgets on and the screens that
/// show it.
/// </summary>
public sealed record SceneRow(
    Guid Id, string Name, ScreenOrientation Orientation, SceneLayout Layout, IReadOnlyList<string?> Playlists, int Widgets, IReadOnlyList<string> Screens);

/// <summary>A scene in its window (rule 8), with what each part would show if published now, and who shows or programs it.</summary>
public sealed record SceneDetails(Guid Id, string Name, ScreenOrientation Orientation, SceneLayout Layout, IReadOnlyList<Guid?> Parts, uint Version)
{
    /// <summary>The fixed media of each part (rule 7 bis), null for a part with a playlist or left black.</summary>
    public IReadOnlyList<Guid?> Fixed { get; init; } = [];

    /// <summary>The contents of the playlist of each part, as they would be published now, or its fixed media.</summary>
    public IReadOnlyList<IReadOnlyList<PublishedContent>> Previews { get; init; } = [];

    /// <summary>The screens that show it.</summary>
    public IReadOnlyList<string> Screens { get; init; } = [];

    /// <summary>The schedules that show it.</summary>
    public int Schedules { get; init; }
}

/// <summary>A scene a screen or a schedule may show (rule 10): only those of its format are offered.</summary>
public sealed record SceneChoice(Guid Id, string Name, ScreenOrientation Orientation, SceneLayout Layout, IReadOnlyList<string> Playlists)
{
    /// <summary>The picture of each part, for its preview in a chooser (interface.md, rule 13): the first media of its playlist or its fixed image or video.</summary>
    public IReadOnlyList<Guid?> Covers { get; init; } = [];
}

/// <summary>What a scene may hold: the five layouts (rule 5), every playlist.</summary>
public sealed record SceneOptions(IReadOnlyList<PlaylistSummary> Playlists)
{
    /// <summary>The images and videos a part may show all the time (rule 7 bis), the most recent first.</summary>
    public IReadOnlyList<Linkivi.Media.Contracts.MediaSummary> Media { get; init; } = [];

    /// <summary>What each playlist would show if published now, for the window of a scene (rule 8): shown in a part as soon as it is chosen.</summary>
    public IReadOnlyDictionary<Guid, IReadOnlyList<PublishedContent>> Previews { get; init; } = new Dictionary<Guid, IReadOnlyList<PublishedContent>>();

    /// <summary>The compositions a part may show all the time (rule 7 bis), the most recent first, with their page.</summary>
    public IReadOnlyList<CompositionSummary> Compositions { get; init; } = [];

    public IReadOnlyDictionary<Guid, PublishedContent> Pages { get; init; } = new Dictionary<Guid, PublishedContent>();
}

/// <summary>A scene as its window posts it.</summary>
public sealed record SceneDraft(string? Name, ScreenOrientation Orientation, SceneLayout Layout, IReadOnlyList<Guid?> Parts)
{
    /// <summary>The fixed media of each part, in place of its playlist (rule 7 bis).</summary>
    public IReadOnlyList<Guid?> Fixed { get; init; } = [];
}

/// <summary>What saving or deleting a scene did; <see cref="Users"/> names the screens that refuse it (rules 12 and 16).</summary>
internal sealed record SceneResult(ScreenOutcome Outcome, Guid? Id = null)
{
    public IReadOnlyList<string> Users { get; init; } = [];

    public int Schedules { get; init; }
}

/// <summary>A scene as a preview draws it: its layout and what each part would show if published now (rule 10).</summary>
public sealed record ScenePreview(Guid Id, string Name, SceneLayout Layout, IReadOnlyList<IReadOnlyList<PublishedContent>> Parts);
