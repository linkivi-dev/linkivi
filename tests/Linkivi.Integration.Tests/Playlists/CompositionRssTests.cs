using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Linkivi.Feeds;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations.Contracts;
using Linkivi.Screens.Player;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.CompositionSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>
/// The Flux RSS element of a composition (compositions.md, rules 11 bis and 11 ter; applications.md, rule 17 bis): its feed read by the
/// server for the composer, its articles read by the screens without « Publier », gone with its application.
/// </summary>
public class CompositionRssTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Reader = "paul@horizon-sa.test";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static string RssPage(string address) => $$"""
        {"v":1,"w":1920,"h":1080,"bg":"#0B1F3A","els":[
          {"id":"e1","type":"text","x":115,"y":350,"w":700,"h":110,"rot":0,"opacity":1,"text":"Actualités","size":96,"color":"#FFFFFF"},
          {"id":"e2","type":"rss","x":860,"y":100,"w":960,"h":880,"rot":0,"opacity":1,"url":"{{address}}","pres":"article","count":3,"seconds":8,
           "showImage":true,"showSummary":true,"showDate":false,"showSource":true,"font":"montserrat","size":44,"align":"center","color":"#FFFFFF","fill":"#123456"}]}
        """;

    [Fact]
    public async Task A_feed_element_shows_its_articles_in_the_composer_and_on_the_screens()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var playlist = await CreateAsync(owner, "Accueil");
        var (id, _) = await CreatedAsync(owner, "Actualités", RssPage(FakeFeedSource.Demo), playlist);

        var composer = await PageAsync(owner, $"/compositions/{id}");
        var read = await FeedAsync(owner, $"/compositions/{id}", FakeFeedSource.Demo, true);
        var kept = Assert.Single((await LibraryAsync(host, horizon)).Select(c => Linkivi.Playlists.Applications.ReadDocument(c.Document).Els[1]));
        await PublishAsync(host, horizon, playlist);
        var (_, token) = await PairAsync(host, owner, "Accueil 1", zone, playlist);
        var device = Device(host, token);
        var page = JsonNode.Parse(Assert.Single((await StateAsync(device)).Images).Composition!)!;
        var feed = page["els"]![1]!["feed"]!.GetValue<string>();
        var news = await device.GetFromJsonAsync<PlayerNews>(new Uri(feed, UriKind.Relative), Ct);

        Assert.Contains("\"rss\":true", composer, StringComparison.Ordinal);
        Assert.Equal(("found", "Horizon SA — Actualités", 5), (read["status"]!.GetValue<string>(), read["title"]!.GetValue<string>(), read["articles"]!.AsArray().Count));
        Assert.StartsWith("/feeds/image?address=", read["articles"]![0]!["image"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Equal((FakeFeedSource.Demo, "article", 3, 8, true, true, false, true), (kept.Url, kept.Pres, kept.Count, kept.Seconds, kept.ShowImage, kept.ShowSummary, kept.ShowDate, kept.ShowSource));
        Assert.Equal(("montserrat", 44d, "center", "#FFFFFF", "#123456"), (kept.Font, kept.Size, kept.Align, kept.Color, kept.Fill));
        Assert.StartsWith("/api/player/v1/feeds/", feed, StringComparison.Ordinal);
        Assert.DoesNotContain(FakeFeedSource.Demo, page["els"]![1]!["feed"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Equal("Nouveau site de Genève ouvert au public", news!.Articles[0].Title);
    }

    [Fact]
    public async Task The_composer_says_when_an_address_is_not_a_feed_and_a_reader_cannot_read_one()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Reader, "Paul"), MemberRole.Viewer);
        var owner = await host.SignedInClientAsync(Owner);
        var reader = await host.SignedInClientAsync(Reader);

        var page = await FeedAsync(owner, "/compositions/new", "https://demo.linkivi.test/page.html", true);
        var written = await FeedAsync(owner, "/compositions/new", "ftp://demo.linkivi.test/rss", true);
        var down = await FeedAsync(owner, "/compositions/new", "https://news.horizon-sa.test/rss", true);
        using var refused = await SendFeedAsync(reader, "/compositions", FakeFeedSource.Demo, true);

        Assert.Equal("notAFeed", page["status"]!.GetValue<string>());
        Assert.Equal("invalid", written["status"]!.GetValue<string>());
        Assert.Equal("unreachable", down["status"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
    }

    [Fact]
    public async Task Without_the_Flux_RSS_application_its_element_is_hidden_and_leaves_the_screens_at_Publier()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var playlist = await CreateAsync(owner, "Accueil");
        var (id, _) = await CreatedAsync(owner, "Actualités", RssPage(FakeFeedSource.Demo), playlist);
        await PublishAsync(host, horizon, playlist);

        await PostAsync(owner, "/settings/apps", "apps", ("app", "rss:off"));
        var composer = await PageAsync(owner, $"/compositions/{id}");
        using var refused = await SendFeedAsync(owner, $"/compositions/{id}", FakeFeedSource.Demo, false);
        var pending = (await PlaylistAsync(host, horizon, playlist)).PublishedRevision != (await PlaylistAsync(host, horizon, playlist)).DraftRevision;
        await PublishAsync(host, horizon, playlist);
        var gone = await PublishedPageAsync(host, horizon, playlist);
        await PostAsync(owner, "/settings/apps?add=true&app=Rss", "install-app", ("app", "rss"));
        await PublishAsync(host, horizon, playlist);
        var back = await PublishedPageAsync(host, horizon, playlist);

        Assert.Contains("\"rss\":false", composer, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, refused.StatusCode);
        Assert.True(pending);
        Assert.Equal(["text"], gone.Els.Select(e => e.Type));
        Assert.Equal(["text", "rss"], back.Els.Select(e => e.Type));
        Assert.Equal(FakeFeedSource.Demo, back.Els[1].Url);
    }

    private static async Task<Linkivi.Playlists.Compositions.CompositionDocument> PublishedPageAsync(AccountsHost host, Guid organization, Guid playlist)
    {
        var item = Linkivi.Playlists.Applications.Deserialize((await PlaylistAsync(host, organization, playlist)).PublishedContent).Single();
        return Linkivi.Playlists.Applications.ReadComposition(item.Application, item.Settings)!.Doc;
    }

    private static async Task<JsonObject> FeedAsync(HttpClient client, string from, string address, bool check)
    {
        using var response = await SendFeedAsync(client, from, address, check);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonObject>(Ct))!;
    }

    /// <summary>« Vérifier » of the composer, with the token of the page it was opened from.</summary>
    private static async Task<HttpResponseMessage> SendFeedAsync(HttpClient client, string from, string address, bool check)
    {
        var token = await AccountsHost.FormTokenAsync(client, from);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/compositions/feed", UriKind.Relative))
        {
            Content = new StringContent(JsonSerializer.Serialize(new { address, check }), System.Text.Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("RequestVerificationToken", token);
        return await client.SendAsync(request, Ct);
    }
}
