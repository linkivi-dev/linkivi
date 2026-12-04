namespace Linkivi.Playlists.Compositions;

/// <summary>The settings of a Composition content (compositions.md, rule 1), kept as JSON in the content like Image and Video.</summary>
public sealed record CompositionSettings
{
    /// <summary>The name in the playlist (« Composition 1 »…).</summary>
    public string Name { get; init; } = "";

    public CompositionDocument Doc { get; init; } = new();
}
