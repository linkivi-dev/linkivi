using System.Net;
using System.Net.Http.Json;
using Linkivi.Feeds;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Playlists;
using Linkivi.Screens.Player;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>
/// The Flux RSS application in a playlist (applications.md, rules 46 to 57; parcours P4): the address checked, the settings saved,
/// the row, what the screens receive and read every 15 minutes, the images of the preview.
/// </summary>
public class PlaylistRssTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Other = "lea@atlas.test";
    private const string Demo = FakeFeedSource.Demo;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task P4_a_feed_checked_then_added_is_shown_by_the_screens_with_its_articles()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(owner, "Bienvenue");
        var path = $"/playlists/{id}?add=rss";

        var column = await PageAsync(owner, $"/playlists/{id}");
        var window = await PageAsync(owner, path);
        var check = await TextAsync(await RssAsync(owner, path, await VersionAsync(host, horizon, id), "check", ("Address", Demo)));
        var afterCheck = await ItemsAsync(host, horizon, id);
        var added = await RssAsync(owner, path, await VersionAsync(host, horizon, id), "save", ("Address", Demo));
        var item = (await ItemsAsync(host, horizon, id)).Single();
        var settings = Applications.ReadRss(item.Application, item.Settings)!;
        var row = await PageAsync(owner, $"/playlists/{id}");
        await PublishAsync(host, horizon, id);
        var (_, token) = await PairAsync(host, owner, "Accueil 1", zone, id);
        var device = Device(host, token);
        var state = await StateAsync(device);
        var feed = state.Images.Single().Feed!;
        var news = await device.GetFromJsonAsync<PlayerNews>(new Uri(feed.Url, UriKind.Relative), Ct);
        using var image = await device.GetAsync(new Uri(news!.Articles[0].Image!, UriKind.Relative), Ct);

        Assert.Contains("data-app=\"rss\"", column, StringComparison.Ordinal);
        Assert.Contains("Web et infos", column, StringComparison.Ordinal);
        Assert.Contains("Collez l’adresse d’un flux RSS", window, StringComparison.Ordinal);
        Assert.Contains("articles · mis à jour", check, StringComparison.Ordinal);
        Assert.Contains("data-feed-data", check, StringComparison.Ordinal);
        Assert.Empty(afterCheck);
        Assert.Equal($"/playlists/{id}?done=Added", added.Headers.Location?.PathAndQuery);
        Assert.Equal((Applications.Rss, 50), (item.Application, item.DurationSeconds));
        Assert.Equal((Demo, "Horizon SA — Actualités", RssSettings.Article, 5, 10), (settings.Address, settings.FeedTitle, settings.Presentation, settings.Articles, settings.SecondsPerArticle));
        Assert.Contains("Horizon SA — Actualités", row, StringComparison.Ordinal);
        Assert.Contains("5 articles", row, StringComparison.Ordinal);
        Assert.Contains("10 s chacun", row, StringComparison.Ordinal);
        Assert.DoesNotContain($"duration-{item.Id}", row, StringComparison.Ordinal);
        Assert.Equal(50, state.Images.Single().DurationSeconds);
        Assert.Equal(("article", 5, 10, "dark", false), (feed.Presentation, feed.Articles, feed.SecondsPerArticle, feed.Look, feed.Qr));
        Assert.Equal("Horizon SA — Actualités", news.Title);
        Assert.Equal("Nouveau site de Genève ouvert au public", news.Articles[0].Title);
        Assert.Equal(HttpStatusCode.OK, image.StatusCode);
        Assert.Equal("image/png", image.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Settings_are_saved_and_shown_under_the_name()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(owner, "Bienvenue");
        await RssAsync(owner, $"/playlists/{id}?add=rss", await VersionAsync(host, horizon, id), "save", ("Address", Demo));
        var content = (await ItemsAsync(host, horizon, id)).Single();

        var dialog = await PageAsync(owner, $"/playlists/{id}?content={content.Id}");
        var saved = await RssAsync(owner, $"/playlists/{id}?content={content.Id}", await VersionAsync(host, horizon, id), "save",
            ("Address", Demo), ("Name", "Actualités"), ("Presentation", "list"), ("Articles", "3"), ("Seconds", "0:08"), ("Image", "on"), ("Qr", "on"), ("Look", "color"),
            ("Period", "on"), ("From", "1.12.2026"), ("To", "31.12.2026"));
        var item = (await ItemsAsync(host, horizon, id)).Single();
        var settings = Applications.ReadRss(item.Application, item.Settings)!;
        var row = await PageAsync(owner, $"/playlists/{id}");

        Assert.Contains("Retirer de la liste", dialog, StringComparison.Ordinal);
        Assert.Contains("data-feed-data", dialog, StringComparison.Ordinal);
        Assert.Equal($"/playlists/{id}?done=Saved", saved.Headers.Location?.PathAndQuery);
        Assert.Equal(24, item.DurationSeconds);
        Assert.Equal(("Actualités", RssSettings.List, true, false, false, true, RssSettings.Color), (settings.Name, settings.Presentation, settings.ShowImage, settings.ShowSummary, settings.ShowDate, settings.Qr, settings.Look));
        Assert.Equal((new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)), (settings.From, settings.To));
        foreach (var word in new[] { "3 articles", "Liste des titres", "8 s chacun", "QR code", "Couleur", "1.12.2026 – 31.12.2026" })
        {
            Assert.Contains(word, row, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task An_address_that_is_not_a_feed_is_refused_but_a_feed_that_does_not_answer_is_kept()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(owner, "Bienvenue");
        var path = $"/playlists/{id}?add=rss";

        var page = await TextAsync(await RssAsync(owner, path, await VersionAsync(host, horizon, id), "save", ("Address", "https://demo.linkivi.test/page.html")));
        var written = await TextAsync(await RssAsync(owner, path, await VersionAsync(host, horizon, id), "save", ("Address", "ftp://demo.linkivi.test/rss")));
        var articles = await TextAsync(await RssAsync(owner, path, await VersionAsync(host, horizon, id), "save", ("Address", Demo), ("Articles", "21")));
        var tooLong = await TextAsync(await RssAsync(owner, path, await VersionAsync(host, horizon, id), "save", ("Address", Demo), ("Articles", "20"), ("Seconds", "4:00")));
        var refused = await ItemsAsync(host, horizon, id);
        var down = await TextAsync(await RssAsync(owner, path, await VersionAsync(host, horizon, id), "check", ("Address", "https://news.horizon-sa.test/rss")));
        var kept = await RssAsync(owner, path, await VersionAsync(host, horizon, id), "save", ("Address", "https://news.horizon-sa.test/rss"));
        var empty = await RssAsync(owner, path, await VersionAsync(host, horizon, id), "save", ("Address", "https://demo.linkivi.test/vide.xml"));

        Assert.Contains("Ce lien n’est pas un flux RSS.", page, StringComparison.Ordinal);
        Assert.Contains("Adresse à corriger.", written, StringComparison.Ordinal);
        Assert.Contains("De 1 à 20 articles.", articles, StringComparison.Ordinal);
        Assert.Contains("60 minutes au plus en tout", tooLong, StringComparison.Ordinal);
        Assert.Empty(refused);
        Assert.Contains("Flux injoignable.", down, StringComparison.Ordinal);
        Assert.Contains("Réessayer", down, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Redirect, kept.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, empty.StatusCode);
        Assert.Equal(2, (await ItemsAsync(host, horizon, id)).Count);
    }

    [Fact]
    public async Task The_images_of_the_preview_are_served_to_the_organization_that_read_the_feed_only()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await host.VerifiedAccountAsync(Other, "Atlas");
        var owner = await host.SignedInClientAsync(Owner);
        var other = await host.SignedInClientAsync(Other);
        var id = await CreateAsync(owner, "Bienvenue");
        var check = await TextAsync(await RssAsync(owner, $"/playlists/{id}?add=rss", await VersionAsync(host, horizon, id), "check", ("Address", Demo)));
        var start = check.IndexOf("/feeds/image?", StringComparison.Ordinal);
        var url = WebUtility.HtmlDecode(check[start..check.IndexOf('"', start)]).Replace("\\u0026", "&", StringComparison.Ordinal);

        using var mine = await owner.GetAsync(new Uri(url, UriKind.Relative), Ct);
        using var theirs = await other.GetAsync(new Uri(url, UriKind.Relative), Ct);
        using var anonymous = await host.CreateClient().GetAsync(new Uri(url, UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.OK, mine.StatusCode);
        Assert.Equal("image/png", mine.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.NotFound, theirs.StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, anonymous.StatusCode);
    }

    [Fact]
    public async Task Turned_off_the_application_adds_nothing_and_its_contents_leave_the_screens_at_the_next_publish()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var id = await CreateAsync(owner, "Bienvenue");
        await RssAsync(owner, $"/playlists/{id}?add=rss", await VersionAsync(host, horizon, id), "save", ("Address", Demo));
        await PublishAsync(host, horizon, id);
        var (_, token) = await PairAsync(host, owner, "Accueil 1", zone, id);
        var before = await StateAsync(Device(host, token));

        await PostAsync(owner, "/settings/apps?disable=rss", "disable-app", ("app", "rss"));
        var window = await PageAsync(owner, $"/playlists/{id}?add=rss");
        await PublishAsync(host, horizon, id);
        var after = await StateAsync(Device(host, token));

        Assert.Single(before.Images);
        Assert.DoesNotContain("Collez l’adresse d’un flux RSS", window, StringComparison.Ordinal);
        Assert.DoesNotContain("data-app=\"rss\"", window, StringComparison.Ordinal);
        Assert.Empty(after.Images);
        Assert.Single(await ItemsAsync(host, horizon, id));
    }

    [Fact]
    public async Task A_screen_reads_only_the_feeds_of_its_own_published_list()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var atlas = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Other, "Atlas"));
        var owner = await host.SignedInClientAsync(Owner);
        var other = await host.SignedInClientAsync(Other);
        var news = await CreateAsync(owner, "Actualités");
        var quiet = await CreateAsync(owner, "Calme");
        await RssAsync(owner, $"/playlists/{news}?add=rss", await VersionAsync(host, horizon, news), "save", ("Address", Demo));
        await PublishAsync(host, horizon, news);
        await PublishAsync(host, horizon, quiet);
        var (_, reader) = await PairAsync(host, owner, "Accueil 1", (await ZonesAsync(host, horizon))[0], news);
        var (_, neighbour) = await PairAsync(host, owner, "Accueil 2", (await ZonesAsync(host, horizon))[0], quiet);
        var (_, stranger) = await PairAsync(host, other, "Atlas 1", (await ZonesAsync(host, atlas))[0]);
        var feed = (await StateAsync(Device(host, reader))).Images.Single().Feed!.Url;
        var image = (await Device(host, reader).GetFromJsonAsync<PlayerNews>(new Uri(feed, UriKind.Relative), Ct))!.Articles[0].Image!;

        foreach (var token in new[] { neighbour, stranger })
        {
            using var articles = await Device(host, token).GetAsync(new Uri(feed, UriKind.Relative), Ct);
            using var picture = await Device(host, token).GetAsync(new Uri(image, UriKind.Relative), Ct);
            Assert.Equal(HttpStatusCode.NotFound, articles.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, picture.StatusCode);
        }
    }

    /// <summary>« Vérifier » (act check) or « Ajouter à la liste » / « Enregistrer » (act save) in the window of a Flux RSS content.</summary>
    private static Task<HttpResponseMessage> RssAsync(HttpClient client, string path, string version, string act, params (string Key, string Value)[] fields)
    {
        var all = new List<(string, string)> { ("Input.Version", version), ("act", act) };
        if (!fields.Any(f => f.Key == "Articles"))
        {
            all.Add(("Articles", "5"));
        }

        if (!fields.Any(f => f.Key == "Seconds"))
        {
            all.Add(("Seconds", "10"));
        }

        if (!fields.Any(f => f.Key == "Presentation"))
        {
            all.AddRange([("Image", "on"), ("Summary", "on"), ("Date", "on"), ("Source", "on")]);
        }

        return PostAsync(client, path, "rss-settings", [.. all, .. fields]);
    }
}
