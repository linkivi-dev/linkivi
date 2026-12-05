using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Linkivi.Feeds;

/// <summary>An article as read from the XML, its image still an address.</summary>
internal sealed record ParsedArticle(string Title, string Summary, DateTimeOffset? PublishedAt, string? Link, Uri? Image);

internal sealed record ParsedFeed(string Title, IReadOnlyList<ParsedArticle> Articles);

/// <summary>
/// Reads RSS 2.0, RSS 1.0 and Atom (applications.md, rule 50; ADR 0024): without DTD nor external entity, elements found by their
/// local name so that namespaces vary freely, HTML reduced to plain text, the 20 most recent articles kept.
/// </summary>
internal static partial class FeedParser
{
    public const int MaxArticles = 20;

    public const int SummaryMaxLength = 300;

    private static readonly XmlReaderSettings Safe = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersFromEntities = 0,
        IgnoreComments = true,
        IgnoreProcessingInstructions = true,
    };

    /// <summary>The feed, or null when the content is not RSS nor Atom (HTML, broken XML, a DTD).</summary>
    public static ParsedFeed? Parse(byte[] content, Uri address)
    {
        XElement root;
        try
        {
            using var reader = XmlReader.Create(new MemoryStream(content), Safe);
            root = XDocument.Load(reader).Root!;
        }
        catch (XmlException)
        {
            return null;
        }

        var (channel, items) = root.Name.LocalName switch
        {
            "rss" => (Child(root, "channel"), Child(root, "channel")?.Elements().Where(e => e.Name.LocalName == "item")),
            "RDF" => (Child(root, "channel"), root.Elements().Where(e => e.Name.LocalName == "item")),
            "feed" => (root, root.Elements().Where(e => e.Name.LocalName == "entry")),
            _ => (null, null),
        };
        if (channel is null || items is null)
        {
            return null;
        }

        var title = PlainText.Of(Text(channel, "title"));
        var articles = items.Select((item, order) => (Article: Read(item, address), Order: order))
            .Where(a => a.Article is not null)
            .OrderByDescending(a => a.Article!.PublishedAt ?? DateTimeOffset.MinValue)
            .ThenBy(a => a.Order)
            .Take(MaxArticles)
            .Select(a => a.Article!)
            .ToList();
        return new ParsedFeed(title.Length > 0 ? title : address.Host, articles);
    }

    private static ParsedArticle? Read(XElement item, Uri address)
    {
        var title = PlainText.Of(Text(item, "title"));
        if (title.Length == 0)
        {
            return null;
        }

        var html = Text(item, "encoded") is { Length: > 0 } encoded ? encoded : Text(item, "content");
        var description = Text(item, "description") is { Length: > 0 } d ? d : Text(item, "summary");
        var summary = PlainText.Cut(PlainText.Of(description.Length > 0 ? description : html), SummaryMaxLength);
        var link = LinkOf(item);
        var page = Absolute(link, address) ?? address;
        var image = ImageOf(item, page, description + html);
        return new ParsedArticle(title, summary, DateOf(item), Absolute(link, address)?.AbsoluteUri, image);
    }

    private static string? LinkOf(XElement item)
    {
        var links = item.Elements().Where(e => e.Name.LocalName == "link").ToList();
        var atom = links.FirstOrDefault(l => (string?)l.Attribute("href") is not null && ((string?)l.Attribute("rel") ?? "alternate") == "alternate");
        return atom is not null ? (string?)atom.Attribute("href") : links.Select(l => l.Value.Trim()).FirstOrDefault(v => v.Length > 0);
    }

    /// <summary>An image attachment, a media thumbnail or content, otherwise the first image of the text.</summary>
    private static Uri? ImageOf(XElement item, Uri page, string html)
    {
        foreach (var element in item.Descendants())
        {
            var name = element.Name.LocalName;
            var type = (string?)element.Attribute("type") ?? "";
            var url = (string?)element.Attribute("url") ?? (string?)element.Attribute("href");
            var isImage = name switch
            {
                "enclosure" => type.StartsWith("image/", StringComparison.OrdinalIgnoreCase),
                "link" => (string?)element.Attribute("rel") == "enclosure" && type.StartsWith("image/", StringComparison.OrdinalIgnoreCase),
                "thumbnail" => true,
                "content" when element.Name.NamespaceName.Contains("search.yahoo.com/mrss", StringComparison.Ordinal) =>
                    (string?)element.Attribute("medium") == "image" || type.StartsWith("image/", StringComparison.OrdinalIgnoreCase),
                _ => false,
            };
            if (isImage && Absolute(url, page) is { } found)
            {
                return found;
            }
        }

        return ImageTag().Match(html) is { Success: true } tag ? Absolute(System.Net.WebUtility.HtmlDecode(tag.Groups[1].Value), page) : null;
    }

    private static DateTimeOffset? DateOf(XElement item)
    {
        foreach (var name in (string[])["pubDate", "published", "updated", "date", "issued"])
        {
            if (Dates.Parse(Text(item, name)) is { } date)
            {
                return date;
            }
        }

        return null;
    }

    private static Uri? Absolute(string? address, Uri basis) =>
        string.IsNullOrWhiteSpace(address) || !Uri.TryCreate(basis, address.Trim(), out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            ? null
            : uri;

    private static XElement? Child(XElement parent, string name) => parent.Elements().FirstOrDefault(e => e.Name.LocalName == name);

    private static string Text(XElement parent, string name) => Child(parent, name)?.Value ?? "";

    [GeneratedRegex("""<img\b[^>]*?\bsrc\s*=\s*["']([^"']+)["']""", RegexOptions.IgnoreCase, 200)]
    private static partial Regex ImageTag();
}

/// <summary>The dates of feeds: RFC 822 for RSS (with named time zones), ISO 8601 for Atom and Dublin Core.</summary>
internal static class Dates
{
    private static readonly Dictionary<string, string> Zones = new(StringComparer.OrdinalIgnoreCase)
    {
        ["GMT"] = "+00:00",
        ["UT"] = "+00:00",
        ["UTC"] = "+00:00",
        ["Z"] = "+00:00",
        ["EST"] = "-05:00",
        ["EDT"] = "-04:00",
        ["CST"] = "-06:00",
        ["CDT"] = "-05:00",
        ["MST"] = "-07:00",
        ["MDT"] = "-06:00",
        ["PST"] = "-08:00",
        ["PDT"] = "-07:00",
        ["CET"] = "+01:00",
        ["CEST"] = "+02:00",
        ["BST"] = "+01:00",
    };

    public static DateTimeOffset? Parse(string text)
    {
        var value = text.Trim();
        if (value.Length == 0)
        {
            return null;
        }

        if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var iso))
        {
            return iso;
        }

        var parts = value.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        if (parts.Count > 0 && parts[0].EndsWith(','))
        {
            parts.RemoveAt(0);
        }

        if (parts.Count > 0)
        {
            var zone = parts[^1];
            parts[^1] = Zones.TryGetValue(zone, out var offset) ? offset
                : zone.Length == 5 && (zone[0] == '+' || zone[0] == '-') && zone[1..].All(char.IsAsciiDigit) ? $"{zone[..3]}:{zone[3..]}"
                : zone;
        }

        return DateTimeOffset.TryParse(string.Join(' ', parts), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var rfc) ? rfc : null;
    }
}
