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
    MediaSort Sort = MediaSort.Recent);
