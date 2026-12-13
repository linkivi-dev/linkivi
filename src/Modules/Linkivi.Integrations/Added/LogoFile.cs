using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Linkivi.Integrations.Added;

/// <summary>
/// The logo of an added provider (administration.md, rule 17): a PNG, or an SVG cleaned of everything that is not a drawing (scripts,
/// events, links outside the file, embedded pages), 100 KB at most. The sign-in page shows it to anyone: nothing in it may run or call out.
/// </summary>
internal static class LogoFile
{
    public const string Png = "image/png";

    public const string Svg = "image/svg+xml";

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private static readonly XNamespace SvgNs = "http://www.w3.org/2000/svg";

    private static readonly XNamespace XLink = "http://www.w3.org/1999/xlink";

    /// <summary>The drawing elements kept; any other element is removed with what it contains.</summary>
    private static readonly HashSet<string> Elements =
    [
        "svg", "g", "path", "circle", "ellipse", "rect", "line", "polyline", "polygon", "defs", "linearGradient", "radialGradient", "stop",
        "clipPath", "mask", "symbol", "use", "title", "desc", "text", "tspan",
    ];

    /// <summary>The type and bytes to keep, or null when the file is neither a PNG nor a readable SVG, or too large.</summary>
    public static (string Type, byte[] Bytes)? Read(byte[] file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (file.Length is 0 or > AddedProvider.LogoMaxBytes)
        {
            return null;
        }

        if (file.AsSpan().StartsWith(PngSignature))
        {
            return (Png, file);
        }

        return Clean(file) is { } svg ? (Svg, svg) : null;
    }

    private static byte[]? Clean(byte[] file)
    {
        XDocument document;
        try
        {
            using var reader = XmlReader.Create(new MemoryStream(file), new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = AddedProvider.LogoMaxBytes * 2,
            });
            document = XDocument.Load(reader);
        }
        catch (XmlException)
        {
            return null;
        }

        if (document.Root is not { } root || root.Name != SvgNs + "svg")
        {
            return null;
        }

        foreach (var comment in document.DescendantNodes().Where(n => n is XComment or XProcessingInstruction).ToList())
        {
            comment.Remove();
        }

        foreach (var element in root.DescendantsAndSelf().ToList())
        {
            if (element.Name.Namespace != SvgNs || !Elements.Contains(element.Name.LocalName))
            {
                element.Remove();
                continue;
            }

            foreach (var attribute in element.Attributes().Where(a => !Kept(a)).ToList())
            {
                attribute.Remove();
            }
        }

        return Encoding.UTF8.GetBytes(root.ToString(SaveOptions.DisableFormatting));
    }

    /// <summary>
    /// No event (« onload »…), no link but to the file itself (« #id »), no style or value that could fetch something (« url(http… »,
    /// « javascript: », « @import »).
    /// </summary>
    private static bool Kept(XAttribute attribute)
    {
        if (attribute.IsNamespaceDeclaration)
        {
            return attribute.Value == SvgNs.NamespaceName || attribute.Value == XLink.NamespaceName;
        }

        var name = attribute.Name.LocalName;
        var value = attribute.Value.Trim();
        if (name.StartsWith("on", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (name == "href")
        {
            return (attribute.Name.Namespace == XNamespace.None || attribute.Name.Namespace == XLink) && value.StartsWith('#');
        }

        if (attribute.Name.Namespace != XNamespace.None)
        {
            return false;
        }

        var lower = value.ToLowerInvariant();
        return !lower.Contains("javascript:", StringComparison.Ordinal) && !lower.Contains("@import", StringComparison.Ordinal)
            && !lower.Contains("expression(", StringComparison.Ordinal) && !OutsideUrl(lower);
    }

    private static bool OutsideUrl(string value)
    {
        for (var at = value.IndexOf("url(", StringComparison.Ordinal); at >= 0; at = value.IndexOf("url(", at + 4, StringComparison.Ordinal))
        {
            if (!value.AsSpan(at + 4).TrimStart().TrimStart("'\"").StartsWith("#"))
            {
                return true;
            }
        }

        return false;
    }
}
