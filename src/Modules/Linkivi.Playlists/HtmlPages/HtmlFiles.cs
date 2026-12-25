namespace Linkivi.Playlists.HtmlPages;

/// <summary>The files a page may have (applications.md, rule 142): code, images, fonts, videos and sounds, named by a plain relative path.</summary>
internal static class HtmlFiles
{
    public const int PathMaxLength = 240;

    private static readonly Dictionary<string, string> Types = new(StringComparer.OrdinalIgnoreCase)
    {
        [".html"] = "text/html",
        [".htm"] = "text/html",
        [".css"] = "text/css",
        [".js"] = "text/javascript",
        [".mjs"] = "text/javascript",
        [".json"] = "application/json",
        [".txt"] = "text/plain",
        [".csv"] = "text/csv",
        [".xml"] = "application/xml",
        [".svg"] = "image/svg+xml",
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".gif"] = "image/gif",
        [".webp"] = "image/webp",
        [".avif"] = "image/avif",
        [".ico"] = "image/x-icon",
        [".bmp"] = "image/bmp",
        [".woff"] = "font/woff",
        [".woff2"] = "font/woff2",
        [".ttf"] = "font/ttf",
        [".otf"] = "font/otf",
        [".mp4"] = "video/mp4",
        [".m4v"] = "video/mp4",
        [".webm"] = "video/webm",
        [".mp3"] = "audio/mpeg",
        [".m4a"] = "audio/mp4",
        [".wav"] = "audio/wav",
        [".ogg"] = "audio/ogg",
    };

    /// <summary>The type read from the extension, or null for a file a page may not have.</summary>
    public static string? TypeOf(string path) => Types.GetValueOrDefault(System.IO.Path.GetExtension(path));

    public static bool IsImage(string type) => type.StartsWith("image/", StringComparison.Ordinal);

    /// <summary>« images/logo.svg », or null for a path that leaves the page or cannot be one.</summary>
    public static string? PathOf(string? path)
    {
        var clean = (path ?? "").Replace('\\', '/');
        while (clean.StartsWith("./", StringComparison.Ordinal))
        {
            clean = clean[2..];
        }

        return clean.Length is 0 or > PathMaxLength
            || clean.Any(c => char.IsControl(c) || c is ':' or '"' or '<' or '>')
            || clean.Split('/').Any(part => part.Trim() is "" or "." or "..")
                ? null
                : clean;
    }
}
