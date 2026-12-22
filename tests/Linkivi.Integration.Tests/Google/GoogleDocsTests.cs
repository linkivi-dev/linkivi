using System.Net;
using Linkivi.Google;
using Linkivi.Google.Contracts;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Playlists;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Google.GoogleSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Google;

/// <summary>The Google Docs documents of a list and of the screens (applications.md, rules 129 to 129 quater; ADR 0045), with the fake Google.</summary>
public class GoogleDocsTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Docs = Applications.GoogleDocs;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_document_joins_the_list_as_its_pages_and_its_window_says_how_to_show_them()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, content) = await PlacedAsync(host, "doc-news");
        var first = await DocumentAsync(host, horizon, list);

        var window = await PageAsync(owner, $"/playlists/{list}?content={content}");
        using var saved = await SaveAsync(host, owner, horizon, list, content, ("Layout", "two"), ("Seconds", "0:30"), ("Trim", ""), ("Surround", "light"), ("Name", "Semaine 52"));
        var settings = await DocumentAsync(host, horizon, list);
        var page = await PageAsync(owner, $"/playlists/{list}");

        Assert.Equal(("doc-news", "Informations internes", 3, 3, "scroll", true), (first.FileId, first.Title, first.Pages.Count, first.Shapes.Count, first.Layout, first.Trim));
        Assert.Contains("https://docs.google.com/document/d/doc-news/edit", window, StringComparison.Ordinal);
        Assert.Contains("3 pages · A4 portrait", window, StringComparison.Ordinal);
        Assert.Contains("Repris de Google le ", window, StringComparison.Ordinal);
        Assert.Equal($"/playlists/{list}?done=Saved", Where(saved));
        Assert.Equal(("two", 30, false, "light", "Semaine 52", 60), (settings.Layout, settings.SecondsPerPage, settings.Trim, settings.Surround, settings.NameShown, settings.TotalSeconds));
        Assert.Contains("Deux pages", page, StringComparison.Ordinal);
        Assert.Contains("3 pages", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_duration_that_does_not_stand_is_refused_and_nothing_changes()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, content) = await PlacedAsync(host, "doc-news");

        using var none = await SaveAsync(host, owner, horizon, list, content, ("Layout", "one"), ("Seconds", "bientôt"));
        using var tooLong = await SaveAsync(host, owner, horizon, list, content, ("Layout", "one"), ("Seconds", "30:00"));

        Assert.Contains("class=\"error\"", await TextAsync(none), StringComparison.Ordinal);
        Assert.Contains("Ce document durerait plus de 60 minutes.", await TextAsync(tooLong), StringComparison.Ordinal);
        Assert.Equal("scroll", (await DocumentAsync(host, horizon, list)).Layout);
    }

    [Fact]
    public async Task The_screen_gets_the_pages_and_how_to_show_them_at_the_next_Publier()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, content) = await PlacedAsync(host, "doc-news");
        var player = await PlayerAsync(host, owner, horizon, list);
        var image = Assert.Single((await StateAsync(player)).Images);
        var document = image.Document!;
        using var first = await player.GetAsync(new Uri(document.Pages[0].Url, UriKind.Relative), Ct);

        using var _ = await SaveAsync(host, owner, horizon, list, content, ("Layout", "one"), ("Surround", "color"));
        var before = Assert.Single((await StateAsync(player)).Images).Document!;
        using var published = await PublishScreensAsync(owner);
        var after = Assert.Single((await StateAsync(player)).Images);

        Assert.Equal(("", 3, "scroll", "#0B1420"), (image.Url, document.Pages.Count, document.Layout, document.Background));
        Assert.Equal(document.Pages.Select(p => p.Url), image.Media!);
        Assert.True(document.Pages[0].Left > 0.05 && document.Pages[2].Bottom < 0.7);
        Assert.Equal((HttpStatusCode.OK, "image/png"), (first.StatusCode, first.Content.Headers.ContentType?.MediaType));
        Assert.Equal("scroll", before.Layout);
        Assert.Equal(("one", 20, "#1F5A8F", 60), (after.Document!.Layout, after.Document.SecondsPerView, after.Document.Background, after.DurationSeconds));
    }

    [Fact]
    public async Task For_portrait_screens_only_a_document_starts_page_by_page()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list) = await StartedAsync(host);
        var zone = (await ZonesAsync(host, horizon))[0];
        var (screen, _) = await PairAsync(host, owner, "Accueil 1", zone, list);
        using var turned = await Screens.ScreenSteps.SaveAsync(
            owner, screen, await ScreenVersionAsync(host, horizon, screen), "Accueil 1", zone, list, ("Input.Orientation", "Portrait"), ("Input.Rotation", "Clockwise"));
        using var picked = await PickForAsync(owner, Docs, list, "doc-news");

        using var added = await AddAsync(owner, list, await VersionAsync(host, horizon, list), "doc-news", app: Docs);

        Assert.Equal("one", (await DocumentAsync(host, horizon, list)).Layout);
    }

    [Fact]
    public async Task Changed_in_Google_the_document_is_taken_again_on_its_own_and_waits_for_Publier()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, content) = await PlacedAsync(host, "doc-news");
        var player = await PlayerAsync(host, owner, horizon, list);
        var google = host.Service<FakeGoogleFiles>();

        google.Docs.Resize("doc-news", 5);
        google.Change("doc-news", FakeGoogleFiles.Changed.AddDays(3));
        await FollowAsync(host, horizon);
        await FinishedAsync(host, horizon);
        var settings = await DocumentAsync(host, horizon, list);
        var playing = Assert.Single((await StateAsync(player)).Images).Document!;
        var window = await PageAsync(owner, $"/playlists/{list}?content={content}");
        using var published = await PublishScreensAsync(owner);
        var shown = Assert.Single((await StateAsync(player)).Images).Document!;

        Assert.Equal((5, 5, true), (settings.Pages.Count, settings.Shapes.Count, settings.AutoUpdated));
        Assert.Equal((3, 5), (playing.Pages.Count, shown.Pages.Count));
        Assert.Contains("Mis à jour automatiquement le ", window, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("doc-long", false)]
    [InlineData("doc-news", true)]
    public async Task A_document_too_long_or_that_cannot_be_read_says_it_in_the_list_and_stays_out_of_the_screens(string file, bool broken)
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        host.Service<FakeGoogleFiles>().Docs.Broken = broken;
        var (owner, horizon, list, _) = await PlacedAsync(host, file);

        var copy = Assert.Single(await FinishedAsync(host, horizon));
        var page = await PageAsync(owner, $"/playlists/{list}");
        var player = await PlayerAsync(host, owner, horizon, list);

        Assert.Equal((GoogleCopyState.Failed, GoogleCopyProblem.Refused), (copy.State, copy.Problem));
        Assert.Contains("Google n’a pas pu donner ce document (100 pages et 10 Mo au plus)", page, StringComparison.Ordinal);
        Assert.Empty((await StateAsync(player)).Images);
    }

    [Fact]
    public async Task A_document_that_turns_out_to_last_more_than_an_hour_stays_out_of_the_screens_until_it_is_shorter()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, content) = await PlacedAsync(host, "doc-news");
        var tooLong = Applications.Write(await DocumentAsync(host, horizon, list) with { Layout = "one", SecondsPerPage = 1800 });
        await InPlaylistsAsync(host, horizon, db => db.Items.ExecuteUpdateAsync(s => s.SetProperty(i => i.Settings, tooLong), Ct));

        var page = await PageAsync(owner, $"/playlists/{list}");
        var window = await PageAsync(owner, $"/playlists/{list}?content={content}");
        var player = await PlayerAsync(host, owner, horizon, list);
        var before = (await StateAsync(player)).Images;
        using var saved = await SaveAsync(host, owner, horizon, list, content, ("Layout", "one"));
        using var published = await PublishScreensAsync(owner);

        Assert.Contains("Dure plus de 60 minutes", page, StringComparison.Ordinal);
        Assert.Contains("il ne passe pas sur les écrans", window, StringComparison.Ordinal);
        Assert.Empty(before);
        Assert.Single((await StateAsync(player)).Images);
    }

    [Fact]
    public async Task A_failed_update_leaves_the_pages_that_play()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, content) = await PlacedAsync(host, "doc-news");
        var before = await DocumentAsync(host, horizon, list);
        host.Service<FakeGoogleFiles>().Docs.Broken = true;

        using var update = await WindowAsync(owner, list, content, await VersionAsync(host, horizon, list), ("act", "update"), ("Layout", "one"), ("Seconds", "0:20"), ("Trim", "on"));
        await FinishedAsync(host, horizon);
        var after = await DocumentAsync(host, horizon, list);
        var window = await PageAsync(owner, $"/playlists/{list}?content={content}");

        Assert.Equal(before.Pages, after.Pages);
        Assert.Equal("one", after.Layout);
        Assert.Contains("Les pages actuelles continuent de passer.", window, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Another_company_neither_sees_the_document_nor_its_pages()
    {
        await using var host = GoogleHost(await postgres.CreateDatabaseAsync());
        var (owner, horizon, list, _) = await PlacedAsync(host, "doc-news");
        var page = (await DocumentAsync(host, horizon, list)).Pages[0];
        var player = await PlayerAsync(host, owner, horizon, list);
        var url = Assert.Single((await StateAsync(player)).Images).Document!.Pages[0].Url;
        var workshop = await OrganizationOfAsync(host, await host.VerifiedAccountAsync("bruno@atelier.test", "Atelier Nord"));
        var other = await host.SignedInClientAsync("bruno@atelier.test");
        var hers = await CreateAsync(other, "Accueil");
        using var installed = await InstallAsync(other, Docs);
        using var connected = await ConnectAsync(other);
        var stranger = await PlayerAsync(host, other, workshop, hers);

        var window = await PageAsync(other, $"/playlists/{hers}?add={Docs}");
        using var added = await AddAsync(other, hers, await VersionAsync(host, workshop, hers), "doc-news", app: Docs);
        using var mine = await owner.GetAsync(new Uri($"/media/{page}", UriKind.Relative), Ct);
        using var theirs = await other.GetAsync(new Uri($"/media/{page}", UriKind.Relative), Ct);
        using var played = await stranger.GetAsync(new Uri(url, UriKind.Relative), Ct);

        Assert.DoesNotContain("Informations internes", window, StringComparison.Ordinal);
        Assert.Empty(await ItemsAsync(host, workshop, hers));
        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.NotFound, HttpStatusCode.NotFound), (mine.StatusCode, theirs.StatusCode, played.StatusCode));
    }

    private static async Task<(HttpClient Owner, Guid Horizon, Guid List)> StartedAsync(AccountsHost host)
    {
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var list = await CreateAsync(owner, "Accueil");
        using var installed = await InstallAsync(owner, Docs);
        using var connected = await ConnectAsync(owner);
        return (owner, horizon, list);
    }

    /// <summary>The document in the list « Accueil » of Horizon SA, its copy finished.</summary>
    private static async Task<(HttpClient Owner, Guid Horizon, Guid List, Guid Content)> PlacedAsync(AccountsHost host, string file)
    {
        var (owner, horizon, list) = await StartedAsync(host);
        using var picked = await PickForAsync(owner, Docs, list, file);
        using var added = await AddAsync(owner, list, await VersionAsync(host, horizon, list), file, app: Docs);
        await FinishedAsync(host, horizon);
        return (owner, horizon, list, Assert.Single(await ItemsAsync(host, horizon, list)).Id);
    }

    private static async Task<GoogleDocsSettings> DocumentAsync(AccountsHost host, Guid organization, Guid list)
    {
        var item = Assert.Single(await ItemsAsync(host, organization, list));
        return Applications.ReadGoogleDocs(item.Application, item.Settings)!;
    }

    /// <summary>« Enregistrer » in the window of the content, with the settings of a new one but for <paramref name="changed"/>.</summary>
    private static async Task<HttpResponseMessage> SaveAsync(AccountsHost host, HttpClient client, Guid organization, Guid list, Guid content, params (string Key, string Value)[] changed)
    {
        (string Key, string Value)[] all = [("Layout", "scroll"), ("Speed", "normal"), ("Seconds", "0:20"), ("Trim", "on"), ("Surround", "dark")];
        return await WindowAsync(client, list, content, await VersionAsync(host, organization, list), [.. all.Where(f => changed.All(c => c.Key != f.Key)), .. changed.Where(c => c.Value.Length > 0)]);
    }

    private static async Task<string> TextAsync(HttpResponseMessage response) => WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(Ct));

    /// <summary>A screen that shows the list, as published now.</summary>
    private static async Task<HttpClient> PlayerAsync(AccountsHost host, HttpClient client, Guid organization, Guid list)
    {
        var (_, token) = await PairAsync(host, client, "Accueil 1", (await ZonesAsync(host, organization))[0], list);
        using var published = await PublishScreensAsync(client);
        return Device(host, token);
    }
}
