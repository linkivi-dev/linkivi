namespace Linkivi.Playlists.Compositions;

/// <summary>
/// The settings of a Composition content: in the draft, only the composition of the library it uses; frozen at « Publier »
/// with its name and its page (compositions.md, rules 1 and 27; ADR 0022, amendment).
/// </summary>
public sealed record CompositionSettings
{
    public Guid? CompositionId { get; init; }

    /// <summary>The name, in a published version.</summary>
    public string Name { get; init; } = "";

    /// <summary>The page, in a published version.</summary>
    public CompositionDocument Doc { get; init; } = new();
}
