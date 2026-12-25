using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace Linkivi.Playlists.HtmlPages;

internal enum HtmlImportRefusal
{
    /// <summary>Neither a .html nor a .zip that can be read.</summary>
    Unreadable,

    /// <summary>Over 20 MB once unzipped, or too many files.</summary>
    TooHeavy,

    /// <summary>A zip without index.html.</summary>
    NoIndex,

    /// <summary>A file that a page may not have.</summary>
    FileRefused,
}

/// <summary>What an import read: the page, or why not; <paramref name="File"/> is the file refused and <paramref name="Size"/> the weight, in bytes.</summary>
internal sealed record HtmlImported(HtmlPackage? Package, HtmlImportRefusal? Refusal = null, string? File = null, long Size = 0);

/// <summary>
/// Reads a page from a .html file or from a .zip with its index.html (applications.md, rule 142). Nothing is written on the disk, and a zip is
/// read up to the limit only, whatever it announces.
/// </summary>
internal static partial class HtmlImport
{
    /// <summary>What Linkivi puts under a page written in the editor (src/Linkivi.Player/src/page/document.ts): it keeps the same look elsewhere.</summary>
    private const string Base = "*{box-sizing:border-box}html,body{height:100%;margin:0;overflow:hidden}body{font-family:\"IBM Plex Sans\",system-ui,sans-serif;background:#fff}";

    private static readonly string[] Ignored = [".ds_store", "thumbs.db", "desktop.ini"];

    public static async Task<HtmlImported> ReadAsync(string fileName, Stream content, CancellationToken cancellationToken = default)
    {
        if (await BytesAsync(content, HtmlPackage.MaxBytes, cancellationToken).ConfigureAwait(false) is not { } bytes)
        {
            return new(null, HtmlImportRefusal.TooHeavy);
        }

        if (HtmlFiles.TypeOf(fileName) == "text/html")
        {
            return bytes.Length is 0 or > HtmlPackage.MaxCode
                ? new(null, bytes.Length == 0 ? HtmlImportRefusal.Unreadable : HtmlImportRefusal.TooHeavy, Size: bytes.Length)
                : new(new HtmlPackage(Text(bytes), "", "", new Dictionary<string, HtmlFile>()), Size: bytes.Length);
        }

        try
        {
            using var zip = new ZipArchive(new MemoryStream(bytes, writable: false), ZipArchiveMode.Read);
            return await UnzipAsync(zip, cancellationToken).ConfigureAwait(false);
        }
        catch (InvalidDataException)
        {
            return new(null, HtmlImportRefusal.Unreadable);
        }
    }

    private static async Task<HtmlImported> UnzipAsync(ZipArchive zip, CancellationToken cancellationToken)
    {
        var entries = zip.Entries.Where(e => !e.FullName.EndsWith('/') && !IsIgnored(e.FullName)).ToList();
        if (entries.Count > HtmlPackage.MaxFiles)
        {
            return new(null, HtmlImportRefusal.TooHeavy, Size: entries.Sum(e => e.Length));
        }

        var paths = entries.Select(e => (Entry: e, Path: HtmlFiles.PathOf(e.FullName))).ToList();
        if (paths.FirstOrDefault(p => p.Path is null || HtmlFiles.TypeOf(p.Path) is null) is { Entry: { } refused })
        {
            return new(null, HtmlImportRefusal.FileRefused, refused.Name);
        }

        // The page that opens first is the highest index.html; what is beside it keeps its place from there.
        var index = paths.Where(p => p.Entry.Name.Equals("index.html", StringComparison.OrdinalIgnoreCase) || p.Entry.Name.Equals("index.htm", StringComparison.OrdinalIgnoreCase))
            .OrderBy(p => p.Path!.Count(c => c == '/')).Select(p => p.Path).FirstOrDefault();
        if (index is null)
        {
            return new(null, HtmlImportRefusal.NoIndex);
        }

        var root = index[..(index.LastIndexOf('/') + 1)];
        var left = HtmlPackage.MaxBytes;
        var html = "";
        var files = new Dictionary<string, HtmlFile>(StringComparer.Ordinal);
        foreach (var (entry, path) in paths.Where(p => p.Path!.StartsWith(root, StringComparison.Ordinal)))
        {
            var stream = await entry.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using (stream.ConfigureAwait(false))
            {
                if (await BytesAsync(stream, left, cancellationToken).ConfigureAwait(false) is not { } bytes)
                {
                    return new(null, HtmlImportRefusal.TooHeavy, Size: entries.Sum(e => e.Length));
                }

                left -= bytes.Length;
                if (path != index)
                {
                    files[path![root.Length..]] = new HtmlFile(HtmlFiles.TypeOf(path)!, Convert.ToBase64String(bytes));
                }
                else if (bytes.Length > HtmlPackage.MaxCode)
                {
                    return new(null, HtmlImportRefusal.TooHeavy, Size: bytes.Length);
                }
                else
                {
                    html = Text(bytes);
                }
            }
        }

        return new(new HtmlPackage(html, "", "", files), Size: HtmlPackage.MaxBytes - left);
    }

    /// <summary>What a computer adds to a zip without telling.</summary>
    private static bool IsIgnored(string path) =>
        path.Replace('\\', '/').Split('/') is var parts
        && (parts.Contains("__MACOSX") || parts.Any(p => p.StartsWith('.') && p != ".") || Ignored.Contains(parts[^1].ToLowerInvariant()) || parts[^1].EndsWith(".map", StringComparison.OrdinalIgnoreCase));

    /// <summary>The bytes, or null past <paramref name="limit"/>.</summary>
    private static async Task<byte[]?> BytesAsync(Stream content, long limit, CancellationToken cancellationToken)
    {
        using var read = new MemoryStream();
        var buffer = new byte[81920];
        while (await content.ReadAsync(buffer, cancellationToken).ConfigureAwait(false) is var count and > 0)
        {
            if (read.Length + count > limit)
            {
                return null;
            }

            read.Write(buffer, 0, count);
        }

        return read.ToArray();
    }

    /// <summary>UTF-8, or Windows-1252 for the pages written long ago.</summary>
    private static string Text(byte[] bytes)
    {
        try
        {
            using var reader = new StreamReader(new MemoryStream(bytes), new UTF8Encoding(false, throwOnInvalidBytes: true));
            return reader.ReadToEnd();
        }
        catch (DecoderFallbackException)
        {
            return CodePagesEncodingProvider.Instance.GetEncoding(1252)!.GetString(bytes);
        }
    }

    /// <summary>« Télécharger »: the page as a zip that any browser opens and that Linkivi can import again.</summary>
    public static byte[] Zip(HtmlPackage package)
    {
        using var content = new MemoryStream();
        using (var zip = new ZipArchive(content, ZipArchiveMode.Create, leaveOpen: true))
        {
            var html = Document().IsMatch(package.Html) ? package.Html : $"<!DOCTYPE html>\n<html>\n<head>\n<meta charset=\"utf-8\">\n<style>{Base}</style>\n</head>\n<body>\n{package.Html}\n</body>\n</html>";
            foreach (var (code, name, head, tag) in new[]
            {
                (package.Css, "style", true, "<link rel=\"stylesheet\" href=\"{0}\">"),
                (package.Js, "script", false, "<script src=\"{0}\"></script>"),
            })
            {
                if (string.IsNullOrWhiteSpace(code))
                {
                    continue;
                }

                var file = Free(name, head ? ".css" : ".js", package.Files);
                Add(zip, file, Encoding.UTF8.GetBytes(code));
                html = Placed(html, tag.Replace("{0}", file, StringComparison.Ordinal), head);
            }

            Add(zip, "index.html", Encoding.UTF8.GetBytes(html));
            foreach (var (path, file) in package.Files.Where(f => !f.Key.Equals("index.html", StringComparison.OrdinalIgnoreCase)))
            {
                Add(zip, path, Convert.FromBase64String(file.Data ?? ""));
            }
        }

        return content.ToArray();
    }

    /// <summary>A whole page, not only what goes in its body.</summary>
    [GeneratedRegex(@"<(!doctype|html|head|body)[\s>]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Document();

    private static string Placed(string html, string tag, bool head)
    {
        var at = html.LastIndexOf(head ? "</head>" : "</body>", StringComparison.OrdinalIgnoreCase);
        return at >= 0 ? html.Insert(at, tag + "\n") : head ? tag + "\n" + html : html + "\n" + tag;
    }

    private static string Free(string name, string extension, IReadOnlyDictionary<string, HtmlFile> files)
    {
        var file = name + extension;
        for (var number = 2; files.ContainsKey(file); number++)
        {
            file = $"{name}-{number}{extension}";
        }

        return file;
    }

    private static void Add(ZipArchive zip, string path, byte[] bytes)
    {
        using var entry = zip.CreateEntry(path).Open();
        entry.Write(bytes);
    }
}
