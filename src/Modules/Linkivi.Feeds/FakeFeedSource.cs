using System.Collections.Concurrent;
using System.Text;

namespace Linkivi.Feeds;

/// <summary>
/// Fixed feeds instead of the web (« Feeds:Source » = « Fake »), for the tests and local work without network (ADR 0024):
/// <c>https://demo.linkivi.test/actualites.xml</c> (RSS, five articles, three images), <c>…/atom.xml</c> (Atom), <c>…/vide.xml</c>
/// (no article), <c>…/page.html</c> (not a feed); any other address does not answer. Tests may serve their own content.
/// </summary>
public sealed class FakeFeedSource : IFeedSource
{
    public const string Demo = "https://demo.linkivi.test/actualites.xml";

    private readonly ConcurrentDictionary<string, Download?> served = new(StringComparer.Ordinal);

    public FakeFeedSource()
    {
        Serve(Demo, News, "application/rss+xml");
        Serve("https://demo.linkivi.test/atom.xml", Atom, "application/atom+xml");
        Serve("https://demo.linkivi.test/vide.xml", """<rss version="2.0"><channel><title>Horizon SA — Agenda</title></channel></rss>""", "application/rss+xml");
        Serve("https://demo.linkivi.test/page.html", "<!DOCTYPE html><html><body><h1>Horizon SA</h1></body></html>", "text/html");
        for (var i = 0; i < Images.Length; i++)
        {
            served[$"https://demo.linkivi.test/images/{i + 1}.png"] = new Download(Convert.FromBase64String(Images[i]), "image/png");
        }
    }

    /// <summary>How many times each address was asked for, to check the 15 minutes between two reads.</summary>
    public ConcurrentDictionary<string, int> Asked { get; } = new(StringComparer.Ordinal);

    /// <summary>Serves this content at this address, from now on.</summary>
    public void Serve(string address, string content, string contentType = "application/rss+xml") =>
        served[address] = new Download(Encoding.UTF8.GetBytes(content), contentType);

    /// <summary>The address no longer answers, as a feed that broke down.</summary>
    public void Break(string address) => served[address] = null;

    Task<Download?> IFeedSource.GetAsync(Uri address, int maxBytes, CancellationToken cancellationToken)
    {
        Asked.AddOrUpdate(address.AbsoluteUri, 1, (_, n) => n + 1);
        return Task.FromResult(served.TryGetValue(address.AbsoluteUri, out var download) && download is { } found && found.Content.Length <= maxBytes ? found : null);
    }

    private const string News = """
        <?xml version="1.0" encoding="utf-8"?>
        <rss version="2.0" xmlns:media="http://search.yahoo.com/mrss/">
          <channel>
            <title>Horizon SA — Actualités</title>
            <link>https://demo.linkivi.test/</link>
            <item>
              <title>Nouveau site de Genève ouvert au public</title>
              <description>&lt;p&gt;Le site accueille le public dès lundi, avec un accueil agrandi et des horaires élargis.&lt;/p&gt;</description>
              <link>https://demo.linkivi.test/geneve</link>
              <pubDate>Sat, 05 Dec 2026 08:00:00 +0100</pubDate>
              <enclosure url="https://demo.linkivi.test/images/1.png" type="image/png" length="200" />
            </item>
            <item>
              <title>Résultats du semestre en hausse</title>
              <description>Le chiffre d'affaires progresse de 6 % sur six mois, porté par les nouveaux services.</description>
              <link>https://demo.linkivi.test/semestre</link>
              <pubDate>Fri, 04 Dec 2026 17:30:00 GMT</pubDate>
            </item>
            <item>
              <title>Journée portes ouvertes le 14 mars</title>
              <description>&lt;img src="/images/2.png" alt=""&gt; Visites du Siège et des ateliers de 10 h à 16 h. Entrée libre, inscription conseillée.</description>
              <link>https://demo.linkivi.test/portes-ouvertes</link>
              <pubDate>Thu, 03 Dec 2026 09:00:00 GMT</pubDate>
            </item>
            <item>
              <title>Le Siège passe au solaire</title>
              <description>1 200 panneaux couvrent désormais le toit et fournissent un tiers de l'électricité du bâtiment.</description>
              <link>https://demo.linkivi.test/solaire</link>
              <pubDate>Wed, 02 Dec 2026 11:00:00 GMT</pubDate>
              <media:thumbnail url="https://demo.linkivi.test/images/3.png" />
            </item>
            <item>
              <title>Horaires d'été dès le 1er juillet</title>
              <description>L'accueil ouvre de 8 h à 17 h du lundi au vendredi pendant l'été.</description>
              <link>https://demo.linkivi.test/horaires</link>
              <pubDate>Tue, 01 Dec 2026 10:00:00 GMT</pubDate>
            </item>
          </channel>
        </rss>
        """;

    private const string Atom = """
        <?xml version="1.0" encoding="utf-8"?>
        <feed xmlns="http://www.w3.org/2005/Atom">
          <title>Horizon SA — Le blog</title>
          <entry>
            <title>Bienvenue sur le blog</title>
            <link href="https://demo.linkivi.test/blog/bienvenue" />
            <updated>2026-12-04T09:00:00Z</updated>
            <summary type="html">&lt;b&gt;Premier&lt;/b&gt; article du blog de Horizon SA.</summary>
          </entry>
        </feed>
        """;

    private static readonly string[] Images =
    [
        "iVBORw0KGgoAAAANSUhEUgAAACAAAAASCAIAAAC1qksFAAAAfElEQVR42mPglrfiUbTnU3blV/UWVA8U1gwX0YkV00sWN8iUNMqXNimVMa+Ws2yUt25XtO1Vtp+s4jRDzWWehtsSTY9V2l4bdHy36fnvMQg8ZBh8wjj0nEnEFbOoWxYxDyzjnlknvLFN/sQwasGoBaMWjFowasGoBfSwAACgjTG1XGfH/wAAAABJRU5ErkJggg==",
        "iVBORw0KGgoAAAANSUhEUgAAACAAAAASCAIAAAC1qksFAAAAa0lEQVR42u3NYQaDABzG4e7xvt0qIyZiYozEmBGRERNjzIiJGLtevxPsFn36Pxd4EjKxE7nWvShEKQ6iEkdxErVoxFlctF5FKzrTm5sZzN2M5mGe5mXeZjIfM5vFfM0vTSKIIIIIIohgi+APJ4F47pLdNnYAAAAASUVORK5CYII=",
        "iVBORw0KGgoAAAANSUhEUgAAACAAAAASCAIAAAC1qksFAAAAgUlEQVR42mOQ74pW6YnX7EvWn5hhMjnHamqB/YxS11mVXnNrA+Y3hS5si17SlbCsP23l5OzV0wvXzinbsKBm09LGLSvbt6/t2blp0p5t0/ftmntg/6LDh1ccPb72xJnNpy7sOHNl3/mbhy/ePXnlEcOoBaMWjFowasGoBaMW0MMCABak8GRD0TvrAAAAAElFTkSuQmCC",
    ];
}
