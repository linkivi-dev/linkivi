using System.Net;
using System.Text;
using Linkivi.Feeds;

namespace Linkivi.Integration.Tests.Feeds;

/// <summary>RSS 2.0, RSS 1.0 and Atom read safely (applications.md, rules 49 and 50; ADR 0024), without network.</summary>
public class FeedParserTests
{
    private static readonly Uri Address = new("https://www.horizon-sa.test/actualites/rss");

    private static ParsedFeed? Parse(string xml) => FeedParser.Parse(Encoding.UTF8.GetBytes(xml), Address);

    [Fact]
    public void Rss_gives_the_title_and_the_articles_most_recent_first_as_plain_text()
    {
        var feed = Parse("""
            <rss version="2.0"><channel><title>Horizon &amp; Cie</title>
              <item><title>Ancien</title><pubDate>Tue, 01 Dec 2026 10:00:00 GMT</pubDate></item>
              <item><title>&lt;b&gt;Récent&lt;/b&gt;</title><description>&lt;p&gt;Un &lt;i&gt;résumé&lt;/i&gt;&amp;nbsp;court.&lt;/p&gt;&lt;script&gt;alert(1)&lt;/script&gt;</description>
                <link>/recent</link><pubDate>Sat, 05 Dec 2026 08:00:00 +0100</pubDate></item>
              <item><title></title><description>Sans titre : ignoré.</description></item>
            </channel></rss>
            """)!;

        Assert.Equal("Horizon & Cie", feed.Title);
        Assert.Equal(["Récent", "Ancien"], feed.Articles.Select(a => a.Title));
        Assert.Equal("Un résumé court.", feed.Articles[0].Summary);
        Assert.Equal("https://www.horizon-sa.test/recent", feed.Articles[0].Link);
        Assert.Equal(new DateTimeOffset(2026, 12, 5, 7, 0, 0, TimeSpan.Zero), feed.Articles[0].PublishedAt);
    }

    [Fact]
    public void The_image_is_an_attachment_a_media_thumbnail_or_the_first_image_of_the_text()
    {
        var feed = Parse("""
            <rss version="2.0" xmlns:media="http://search.yahoo.com/mrss/"><channel><title>T</title>
              <item><title>Pièce jointe</title><enclosure url="https://cdn.test/a.jpg" type="image/jpeg" /></item>
              <item><title>Vignette</title><media:thumbnail url="https://cdn.test/b.png" /></item>
              <item><title>Dans le texte</title><link>https://www.horizon-sa.test/c/</link><description>&lt;img src="img/c.webp"&gt; texte</description></item>
              <item><title>Son</title><enclosure url="https://cdn.test/d.mp3" type="audio/mpeg" /></item>
            </channel></rss>
            """)!;

        Assert.Equal(["https://cdn.test/a.jpg", "https://cdn.test/b.png", "https://www.horizon-sa.test/c/img/c.webp", null], feed.Articles.Select(a => a.Image?.AbsoluteUri));
    }

    [Fact]
    public void Atom_and_rss_1_are_read_too()
    {
        var atom = Parse("""
            <feed xmlns="http://www.w3.org/2005/Atom"><title>Blog</title>
              <entry><title>Billet</title><link rel="alternate" href="https://blog.test/billet"/><updated>2026-12-04T09:00:00Z</updated><summary>Résumé</summary></entry>
            </feed>
            """)!;
        var rdf = Parse("""
            <rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#" xmlns="http://purl.org/rss/1.0/" xmlns:dc="http://purl.org/dc/elements/1.1/">
              <channel><title>Ancien format</title></channel>
              <item><title>Article</title><link>https://old.test/a</link><dc:date>2026-12-03T10:00:00+01:00</dc:date></item>
            </rdf:RDF>
            """)!;

        Assert.Equal(("Blog", "Billet", "https://blog.test/billet", "Résumé"), (atom.Title, atom.Articles[0].Title, atom.Articles[0].Link, atom.Articles[0].Summary));
        Assert.Equal(new DateTimeOffset(2026, 12, 4, 9, 0, 0, TimeSpan.Zero), atom.Articles[0].PublishedAt);
        Assert.Equal(("Ancien format", "Article"), (rdf.Title, rdf.Articles[0].Title));
        Assert.Equal(new DateTimeOffset(2026, 12, 3, 9, 0, 0, TimeSpan.Zero), rdf.Articles[0].PublishedAt);
    }

    [Fact]
    public void A_dtd_an_html_page_or_broken_xml_is_not_a_feed()
    {
        Assert.Null(Parse("""<?xml version="1.0"?><!DOCTYPE rss [<!ENTITY x SYSTEM "file:///etc/passwd">]><rss><channel><title>&x;</title></channel></rss>"""));
        Assert.Null(Parse("<!DOCTYPE html><html><body>Page</body></html>"));
        Assert.Null(Parse("<rss><channel><title>Coupé"));
        Assert.Null(Parse("<note>Autre XML</note>"));
    }

    [Fact]
    public void A_feed_keeps_twenty_articles_and_a_summary_of_300_characters_cut_after_a_word()
    {
        var items = string.Concat(Enumerable.Range(1, 30).Select(i => $"<item><title>A{i}</title><description>{string.Join(' ', Enumerable.Repeat("mot", 120))}</description></item>"));
        var feed = Parse($"<rss><channel><title>T</title>{items}</channel></rss>")!;

        Assert.Equal(20, feed.Articles.Count);
        Assert.Equal("A1", feed.Articles[0].Title);
        Assert.True(feed.Articles[0].Summary.Length <= 300);
        Assert.EndsWith("mot…", feed.Articles[0].Summary, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("127.0.0.1", false)]
    [InlineData("10.1.2.3", false)]
    [InlineData("172.20.0.1", false)]
    [InlineData("192.168.1.249", false)]
    [InlineData("169.254.169.254", false)]
    [InlineData("100.64.0.1", false)]
    [InlineData("0.0.0.0", false)]
    [InlineData("224.0.0.1", false)]
    [InlineData("::1", false)]
    [InlineData("fe80::1", false)]
    [InlineData("fd00::1", false)]
    [InlineData("::ffff:127.0.0.1", false)]
    [InlineData("::ffff:192.168.0.1", false)]
    [InlineData("64:ff9b::a00:1", false)]
    [InlineData("93.184.215.14", true)]
    [InlineData("8.8.8.8", true)]
    [InlineData("2606:4700::6810:84e5", true)]
    [InlineData("::ffff:8.8.8.8", true)]
    public void Only_public_addresses_are_reached(string address, bool reached) =>
        Assert.Equal(reached, PublicAddress.IsPublic(IPAddress.Parse(address)));
}
