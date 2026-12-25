using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Media.Contracts;
using Linkivi.Modularity;
using Linkivi.Organizations;
using Linkivi.Organizations.Billing;
using Linkivi.Organizations.Contracts;
using Linkivi.Playlists.HtmlPages;
using Linkivi.Screens.Player;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Organizations.OfferLimitSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.HtmlPageSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.RemoteSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>The Page HTML application (applications.md, rules 139 to 150): who has it, what is saved, what the screens receive and say.</summary>
public class HtmlPageTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Paul = "paul@atlas.test";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Essentiel_sees_the_application_with_Pro_and_neither_installs_it_nor_saves_a_page()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);

        var store = await PageAsync(owner, "/settings/apps?add=true&app=HtmlPage");
        using var forced = await InstallAsync(owner);
        using var refused = await PutAsync(owner, "new", "Visite", "<h1>Visite</h1>");
        using var import = await ImportAsync(owner, "a.html", "<h1>a</h1>"u8.ToArray());
        await OnPlanAsync(host, horizon, Plan.Free);
        var trial = await PageAsync(owner, "/settings/apps?add=true&app=HtmlPage");
        using var installed = await InstallAsync(owner);
        var tab = await PageAsync(owner, "/media");

        Assert.Contains("data-needs-pro", store, StringComparison.Ordinal);
        Assert.Contains("Cette application fait partie de l’offre Pro.", store, StringComparison.Ordinal);
        Assert.DoesNotContain("value=\"html-page\"", store, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, refused.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, import.StatusCode);
        Assert.DoesNotContain("data-needs-pro", trial, StringComparison.Ordinal);
        Assert.Contains("Pages HTML", tab, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Back_to_Essentiel_the_screens_keep_the_page_and_nobody_changes_it()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await ProAsync(host, Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        using var _ = await InstallAsync(owner);
        var list = await CreateAsync(owner, "Accueil");
        var page = await SavedAsync(await PutAsync(owner, "new", "Visite", "<h1>Visite</h1>", playlist: list));
        var (_, token) = await PairAsync(host, owner, "Accueil 1", (await ZonesAsync(host, horizon))[0], list);
        await PublishScreensAsync(owner);
        await OnPlanAsync(host, horizon, Plan.Essential);

        var state = await StateAsync(Device(host, token));
        using var refused = await PutAsync(owner, page.Id.ToString(), "Autre", "<h1>Autre</h1>", page.Version);
        using var tab = await owner.GetAsync(new Uri("/media/pages", UriKind.Relative), Ct);
        var media = await PageAsync(owner, "/media");
        var row = await PageAsync(owner, $"/playlists/{list}");

        Assert.NotNull(Assert.Single(state.Images).Html);
        Assert.Equal(HttpStatusCode.NotFound, refused.StatusCode);
        Assert.Equal("/media", tab.Headers.Location?.PathAndQuery);
        Assert.DoesNotContain("Pages HTML", media, StringComparison.Ordinal);
        Assert.Contains("Visite", row, StringComparison.Ordinal);
        Assert.DoesNotContain("data-app=\"html-page\"", row, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_page_joins_its_list_and_reaches_the_screens_only_once_published()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await ProAsync(host, Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        using var _ = await InstallAsync(owner);
        var list = await CreateAsync(owner, "Accueil");
        var (id, version) = await SavedAsync(await PutAsync(owner, "new", "Visite", "<h1>Un</h1>", playlist: list, files: ("img/logo.svg", "<svg/>"u8.ToArray())));
        var (_, token) = await PairAsync(host, owner, "Accueil 1", (await ZonesAsync(host, horizon))[0], list);
        await PublishScreensAsync(owner);
        var device = Device(host, token);

        var first = Assert.Single((await StateAsync(device)).Images);
        var shown = await PackageAsync(device, first.Html!.Url);
        // The file was sent before: the editor only names it.
        await SavedAsync(await PutAsync(owner, id.ToString(), "Visite", "<h1>Deux</h1>", version, files: ("img/logo.svg", null)));
        var waiting = Assert.Single((await StateAsync(device)).Images);
        var pending = await PageAsync(owner, "/screens");
        await PublishScreensAsync(owner);
        var after = Assert.Single((await StateAsync(device)).Images);
        var changed = await PackageAsync(device, after.Html!.Url);
        using var old = await PutAsync(owner, id.ToString(), "Visite", "<h1>Trois</h1>", version);
        using var elsewhere = await device.GetAsync(new Uri(PlayerEndpoints.Prefix + "/pages/" + Guid.NewGuid(), UriKind.Relative), Ct);

        Assert.Equal((20, "<h1>Un</h1>", "image/svg+xml"), (first.DurationSeconds, shown.Html, shown.Files["img/logo.svg"].Type));
        Assert.Equal(first.Html.Url, waiting.Html!.Url);
        Assert.Contains("Publier", pending, StringComparison.Ordinal);
        Assert.NotEqual(first.Html.Url, after.Html.Url);
        Assert.Equal(("<h1>Deux</h1>", Convert.ToBase64String("<svg/>"u8.ToArray())), (changed.Html, changed.Files["img/logo.svg"].Data));
        Assert.Equal(HttpStatusCode.Conflict, old.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, elsewhere.StatusCode);
    }

    [Fact]
    public async Task A_blocked_page_is_told_by_the_screen_and_shown_in_the_list()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await ProAsync(host, Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        using var _ = await InstallAsync(owner);
        var list = await CreateAsync(owner, "Accueil");
        await SavedAsync(await PutAsync(owner, "new", "Visite", "<h1>Visite</h1>", playlist: list));
        var (_, token) = await PairAsync(host, owner, "Accueil 1", (await ZonesAsync(host, horizon))[0], list);
        await PublishScreensAsync(owner);
        var device = Device(host, token);
        var document = Guid.Parse(Assert.Single((await StateAsync(device)).Images).Html!.Url.Split('/')[^1]);

        var before = await PageAsync(owner, $"/playlists/{list}");
        await BeatAsync(device, [document]);
        var blocked = await PageAsync(owner, $"/playlists/{list}");
        await BeatAsync(device, []);
        var after = await PageAsync(owner, $"/playlists/{list}");

        Assert.DoesNotContain("data-html-blocked", before, StringComparison.Ordinal);
        Assert.Contains("Page bloquée", blocked, StringComparison.Ordinal);
        Assert.Contains("« Visite » se bloque sur l’écran « Accueil 1 ».", blocked, StringComparison.Ordinal);
        Assert.DoesNotContain("data-html-blocked", after, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Another_company_sees_nothing_of_a_page_and_a_viewer_changes_none()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await ProAsync(host, Owner, "Horizon SA");
        await ProAsync(host, Paul, "Atlas");
        var owner = await host.SignedInClientAsync(Owner);
        using var _ = await InstallAsync(owner);
        var (id, version) = await SavedAsync(await PutAsync(owner, "new", "Visite", "<h1>Visite</h1>"));
        var paul = await host.SignedInClientAsync(Paul);
        using var __ = await InstallAsync(paul);
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync("lea@horizon-sa.test", "Ailleurs"), MemberRole.Viewer);
        var viewer = await host.SignedInClientAsync("lea@horizon-sa.test");

        using var read = await paul.GetAsync(Content(id), Ct);
        using var changed = await PutAsync(paul, id.ToString(), "Pris", "<h1>Pris</h1>", version);
        var paulsTab = await PageAsync(paul, "/media/pages");
        var paulsList = await CreateAsync(paul, "Hall");
        using var stolen = await PostAsync(paul, $"/playlists/{paulsList}?add=html-page", "add-pages",
            ("Input.Version", (await InPlaylistsAsync(host, await OrganizationIdAsync(host, "Atlas"), db => db.Playlists.SingleAsync(Ct))).Version.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("PageIds", id.ToString()));
        using var viewed = await viewer.GetAsync(Content(id), Ct);
        var viewersTab = await PageAsync(viewer, "/media/pages");
        using var written = await ViewerPutAsync(viewer, id, version);

        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, changed.StatusCode);
        Assert.DoesNotContain("Visite", paulsTab, StringComparison.Ordinal);
        Assert.Empty(await InPlaylistsAsync(host, await OrganizationIdAsync(host, "Atlas"), db => db.Items.ToListAsync(Ct)));
        Assert.Equal(HttpStatusCode.OK, viewed.StatusCode);
        Assert.Contains("Visite", viewersTab, StringComparison.Ordinal);
        Assert.DoesNotContain("Nouvelle page", viewersTab, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Forbidden, written.StatusCode);
        Assert.Equal("Visite", (await InPlaylistsAsync(host, horizon, db => db.HtmlPages.SingleAsync(Ct))).Name);
    }

    [Fact]
    public async Task Pages_count_in_the_storage_and_a_full_one_refuses_a_heavier_page_only()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await ProAsync(host, Owner, "Horizon SA");
        await LimitsAsync(host, horizon, pro: new PlanLimits(1024, 60, 1));
        var owner = await host.SignedInClientAsync(Owner);
        using var _ = await InstallAsync(owner);

        var (id, version) = await SavedAsync(await PutAsync(owner, "new", "Visite", "<h1>Visite</h1>", files: ("a.png", new byte[3000])));
        await InPlaylistsAsync(host, horizon, db => db.HtmlPages.ExecuteUpdateAsync(p => p.SetProperty(x => x.Size, (1024L * 1024 * 1024) - 10), Ct));
        version = await InPlaylistsAsync(host, horizon, db => db.HtmlPages.Select(p => p.Version).SingleAsync(Ct));
        var full = await RefusalAsync(await PutAsync(owner, "new", "Autre", "<h1>Autre page</h1>"));
        var lighter = await SavedAsync(await PutAsync(owner, id.ToString(), "Visite", "<h1>Plus courte</h1>", version));
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(horizon);
        var used = (await Task.WhenAll(scope.ServiceProvider.GetServices<IStoredSpace>().Select(s => s.UsedAsync(Ct)))).Sum();

        Assert.NotEmpty(full);
        Assert.Equal(id, lighter.Id);
        Assert.Equal("<h1>Plus courte</h1>h1{color:red}".Length, used);
    }

    [Fact]
    public async Task Deleted_a_page_leaves_its_lists_and_its_files_go_once_no_screen_shows_them()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await ProAsync(host, Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        using var _ = await InstallAsync(owner);
        var list = await CreateAsync(owner, "Accueil");
        var (id, _) = await SavedAsync(await PutAsync(owner, "new", "Visite", "<h1>Visite</h1>", playlist: list));
        await PublishAsync(host, horizon, list);

        using var copied = await PostAsync(owner, "/media/pages", "html-page-act", ("duplicate", id.ToString()));
        var names = await InPlaylistsAsync(host, horizon, db => db.HtmlPages.OrderBy(p => p.CreatedAt).Select(p => p.Name).ToListAsync(Ct));
        var question = await PageAsync(owner, $"/media/pages?delete={id}");
        await InPlaylistsAsync(host, horizon, db => db.HtmlPageDocuments.ExecuteUpdateAsync(d => d.SetProperty(x => x.CreatedAt, x => x.CreatedAt.AddHours(-1)), Ct));
        using var deleted = await PostAsync(owner, $"/media/pages?delete={id}", "delete-html-page");
        var items = await ItemsAsync(host, horizon, list);
        var whilePublished = await InPlaylistsAsync(host, horizon, db => db.HtmlPageDocuments.CountAsync(Ct));
        await PublishAsync(host, horizon, list);
        await SavedAsync(await PutAsync(owner, "new", "Suivante", "<h1>Suivante</h1>"));
        var afterwards = await InPlaylistsAsync(host, horizon, db => db.HtmlPageDocuments.CountAsync(Ct));

        Assert.Equal("/media/pages?done=Duplicated", copied.Headers.Location?.PathAndQuery);
        Assert.Equal(["Visite", "Copie de Visite"], names);
        Assert.Contains("Elle est aussi retirée de la liste « Accueil ».", question, StringComparison.Ordinal);
        Assert.Equal("/media/pages?done=Deleted", deleted.Headers.Location?.PathAndQuery);
        Assert.Empty(items);
        Assert.Equal(2, whilePublished);
        Assert.Equal(2, afterwards);
    }

    [Fact]
    public async Task The_code_leaves_as_data_never_as_a_page_of_this_site()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await ProAsync(host, Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        using var _ = await InstallAsync(owner);
        var (id, _) = await SavedAsync(await PutAsync(owner, "new", "Visite", "<h1>Visite</h1><script>alert(1)</script>", files: [("film.mp4", new byte[9]), ("a.png", new byte[9])]));

        using var content = await owner.GetAsync(Content(id), Ct);
        using var thumb = await owner.GetAsync(new Uri($"/media/pages/{id}/content?thumb=true", UriKind.Relative), Ct);
        using var download = await owner.GetAsync(new Uri($"/media/pages/{id}/download", UriKind.Relative), Ct);
        var again = await JsonAsync(await ImportAsync(owner, "Visite.zip", await download.Content.ReadAsByteArrayAsync(Ct)));
        var small = await JsonAsync(thumb);

        Assert.Equal(("application/json", "nosniff"), (content.Content.Headers.ContentType?.MediaType, string.Join(",", content.Headers.GetValues("X-Content-Type-Options"))));
        Assert.Equal(("application/zip", "attachment"), (download.Content.Headers.ContentType?.MediaType, download.Content.Headers.ContentDisposition?.DispositionType));
        Assert.Contains("<h1>Visite</h1>", again.GetProperty("package").GetProperty("html").GetString(), StringComparison.Ordinal);
        Assert.Equal(("", "<h1>Figée</h1>"), (small.GetProperty("js").GetString(), small.GetProperty("still").GetString()));
        Assert.Equal(["a.png"], small.GetProperty("files").EnumerateObject().Select(f => f.Name));
    }

    private static Uri Content(Guid id) => new($"/media/pages/{id}/content", UriKind.Relative);

    private static async Task<PlayerHtmlPackage> PackageAsync(HttpClient device, string url) =>
        (await device.GetFromJsonAsync<PlayerHtmlPackage>(new Uri(url, UriKind.Relative), new JsonSerializerOptions(JsonSerializerDefaults.Web), Ct))!;

    private static async Task BeatAsync(HttpClient device, Guid[] blocked) =>
        (await device.PostAsJsonAsync(Api("heartbeat"), new PlayerHeartbeat("web", "1.0", null) { BlockedPages = blocked }, Ct)).EnsureSuccessStatusCode();

    private static async Task<Guid> OrganizationIdAsync(AccountsHost host, string name)
    {
        await using var scope = host.Request();
        return await scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>().Organizations.IgnoreQueryFilters().Where(o => o.Name == name).Select(o => o.Id).SingleAsync(Ct);
    }

    /// <summary>A viewer has no form with a token on the pages of the lists; the one of the account serves.</summary>
    private static async Task<HttpResponseMessage> ViewerPutAsync(HttpClient viewer, Guid id, uint version)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, new Uri($"/media/pages/{id}", UriKind.Relative))
        {
            Content = JsonContent.Create(new HtmlPageSave(version, "Pris", "<h1>Pris</h1>", "", "", null, null, null, null)),
        };
        request.Headers.Add("RequestVerificationToken", await AccountsHost.FormTokenAsync(viewer, "/account"));
        return await viewer.SendAsync(request, Ct);
    }
}
