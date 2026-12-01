using Linkivi.Playlists.Contracts;

namespace Linkivi.Playlists.Pages;

/// <summary>The formats a content of a playlist is shown in, after the screens that show the playlist (rule 16).</summary>
public enum PreviewFormats
{
    Landscape,
    Portrait,
    Both,
}

internal static class PreviewFormat
{
    public static PreviewFormats Of(IReadOnlyCollection<PlaylistScreen> screens) =>
        screens.Any(s => s.IsPortrait) ? screens.All(s => s.IsPortrait) ? PreviewFormats.Portrait : PreviewFormats.Both : PreviewFormats.Landscape;
}
