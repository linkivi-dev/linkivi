namespace Linkivi.Media;

internal enum MediaShape
{
    Landscape,
    Portrait,
    Square,
}

internal enum MediaSort
{
    Recent,
    Name,
    Size,
}

/// <summary>What the « Filtres » panel of Médias keeps (medias.md, rule 6); null is « any ».</summary>
internal sealed record MediaFilter(
    string? Search = null, MediaKind? Kind = null, MediaState? State = null, bool? Used = null, MediaShape? Shape = null, int? AddedDays = null,
    MediaSort Sort = MediaSort.Recent)
{
    /// <summary>Only these media: those of the folder the page shows (interface.md, rule 21).</summary>
    public IReadOnlyCollection<Guid>? Only { get; init; }

    /// <summary>Not these media: those put in a folder, left out of the page outside folders.</summary>
    public IReadOnlyCollection<Guid>? Except { get; init; }
}
