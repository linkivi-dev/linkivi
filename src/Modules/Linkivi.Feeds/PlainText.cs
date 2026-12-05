using System.Net;
using System.Text.RegularExpressions;

namespace Linkivi.Feeds;

/// <summary>The HTML of titles and summaries reduced to plain text (applications.md, rule 49): nothing of it reaches a screen as markup.</summary>
internal static partial class PlainText
{
    public static string Of(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return "";
        }

        try
        {
            var text = Hidden().Replace(html, " ");
            text = Tag().Replace(text, " ");
            text = WebUtility.HtmlDecode(WebUtility.HtmlDecode(text));
            text = Tag().Replace(text, " ");
            return Spaces().Replace(text, " ").Trim();
        }
        catch (RegexMatchTimeoutException)
        {
            return "";
        }
    }

    /// <summary>At most <paramref name="max"/> characters, cut after a whole word, with « … ».</summary>
    public static string Cut(string text, int max)
    {
        if (text.Length <= max)
        {
            return text;
        }

        var cut = text[..(max - 1)];
        var space = cut.LastIndexOf(' ');
        return (space > max / 2 ? cut[..space] : cut).TrimEnd(' ', ',', ';', ':', '.') + "…";
    }

    [GeneratedRegex("<(script|style)\\b[^>]*>.*?</\\1\\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline, 200)]
    private static partial Regex Hidden();

    [GeneratedRegex("<[^>]*>", RegexOptions.None, 200)]
    private static partial Regex Tag();

    [GeneratedRegex("\\s+", RegexOptions.None, 200)]
    private static partial Regex Spaces();
}
