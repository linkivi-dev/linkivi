namespace Linkivi.Media.Contracts;

public static class LibraryCopyLinks
{
    /// <summary>The media a copy made: its window, or the library searched by name for the images of a file with several pages.</summary>
    public static string See(LibraryCopyView copy)
    {
        ArgumentNullException.ThrowIfNull(copy);
        return copy.Media.Count == 1 ? $"/media?open={copy.Media[0]}" : "/media?q=" + Uri.EscapeDataString(copy.Name);
    }
}
