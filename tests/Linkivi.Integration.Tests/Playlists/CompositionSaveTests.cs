using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations.Contracts;
using Linkivi.Playlists;
using Linkivi.Playlists.Compositions;
using Linkivi.Media.Contracts;
using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>The composer's saves, templates and rights, and the composition sent to the player (compositions.md, rules 1, 18 to 21, 25 to 28).</summary>
public class CompositionSaveTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Reader = "paul@horizon-sa.test";
    private const string Other = "lea@atlas.test";

    private static string Page(Guid? image = null) => $$"""
        {"v":1,"w":1920,"h":1080,"bg":"#0B1F3A","els":[
          {"id":"e1","type":"text","x":115,"y":350,"w":840,"h":110,"rot":0,"opacity":1,"text":"Bienvenue chez Horizon SA","size":96,"weight":700,"color":"#FFFFFF"},
          {"id":"e2","type":"image","x":1040,"y":108,"w":768,"h":864,"rot":0,"opacity":1,"media":{{(image is { } id ? $"\"{id}\"" : "null")}}},
          {"id":"e3","type":"qr","x":115,"y":760,"w":170,"h":170,"rot":0,"opacity":1,"url":"https://horizon-sa.test/plan"}]}
        """;

    [Fact]
    public async Task The_first_save_adds_the_composition_where_it_was_dropped_the_next_ones_change_it_a_stale_one_is_refused()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var (playlist, _) = await PublishedPlaylistAsync(host, owner, horizon, "Accueil", "Façade", "Hall");
        var composer = await PageAsync(owner, $"/playlists/{playlist}/compositions/new?at=2");

        var created = await SaveAsync(owner, playlist, "new", await VersionAsync(host, horizon, playlist), "Composition 1", Page(), at: 1);
        var saved = await created.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken);
        var content = Guid.Parse(saved!["contentId"]!.GetValue<string>());
        var changed = await SaveAsync(owner, playlist, content.ToString(), saved["version"]!.ToString(), "Accueil du matin", Page());
        var stale = await SaveAsync(owner, playlist, content.ToString(), saved["version"]!.ToString(), "Trop tard", Page());
        var gone = await SaveAsync(owner, playlist, Guid.NewGuid().ToString(), await VersionAsync(host, horizon, playlist), "Perdue", Page());
        var nameless = await SaveAsync(owner, playlist, content.ToString(), await VersionAsync(host, horizon, playlist), " ", Page());

        Assert.Contains("\"name\":\"Composition 1\"", composer, StringComparison.Ordinal);
        Assert.Contains("\"at\":1", composer, StringComparison.Ordinal);
        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.Conflict, HttpStatusCode.NotFound, HttpStatusCode.BadRequest),
            (created.StatusCode, changed.StatusCode, stale.StatusCode, gone.StatusCode, nameless.StatusCode));
        var items = await ItemsAsync(host, horizon, playlist);
        Assert.Equal([Applications.Image, Applications.Composition, Applications.Image], items.Select(i => i.Application));
        Assert.Equal(10, items[1].DurationSeconds);
        var settings = Applications.ReadComposition(items[1].Application, items[1].Settings)!;
        Assert.Equal(("Accueil du matin", 3, "Bienvenue chez Horizon SA"), (settings.Name, settings.Doc.Els.Count, settings.Doc.Els[0].Text));
        var list = await PageAsync(owner, $"/playlists/{playlist}");
        Assert.Contains($"href=\"/playlists/{playlist}/compositions/{content}\"", list, StringComparison.Ordinal);
        Assert.Contains("data-composition=", list, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_media_on_the_page_is_used_by_the_list_and_reaches_the_player_with_its_address()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var owner = await host.SignedInClientAsync(Owner);
        var images = await ImagesAsync(host, owner, horizon, "Façade");
        var playlist = await CreateAsync(owner, "Accueil");
        var saved = await SaveAsync(owner, playlist, "new", await VersionAsync(host, horizon, playlist), "Composition 1", Page(images[0]));
        saved.EnsureSuccessStatusCode();
        var (_, token) = await PairAsync(host, owner, "Accueil 1", accueil, playlist);
        await PublishAsync(host, horizon, playlist);

        var dialog = await PageAsync(owner, $"/media?delete={images[0]}");
        var state = await StateAsync(Device(host, token));
        var shown = Assert.Single(state.Images);
        var page = JsonNode.Parse(shown.Composition!)!;
        var address = page["els"]![1]!["src"]!.GetValue<string>();
        var file = await Device(host, token).GetAsync(new Uri(address, UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Contains("« Façade » est utilisée", dialog, StringComparison.Ordinal);
        Assert.Equal("", shown.Url);
        Assert.Equal([address], shown.Media);
        Assert.Equal($"/api/player/v1/media/{images[0]}", address);
        Assert.Equal(HttpStatusCode.OK, file.StatusCode);
        Assert.Equal("https://horizon-sa.test/plan", page["els"]![2]!["url"]!.GetValue<string>());
    }

    [Fact]
    public async Task An_image_retouched_replaces_the_original_on_the_page_of_the_draft()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var images = await ImagesAsync(host, owner, horizon, "Façade", "Façade retouchée");
        var playlist = await CreateAsync(owner, "Accueil");
        (await SaveAsync(owner, playlist, "new", await VersionAsync(host, horizon, playlist), "Composition 1", Page(images[0]))).EnsureSuccessStatusCode();

        await using (var scope = host.Request())
        {
            scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(horizon);
            await scope.ServiceProvider.GetRequiredService<IMediaUsage>().ReplaceAsync(images[0], images[1], TestContext.Current.CancellationToken);
        }

        var item = Assert.Single(await ItemsAsync(host, horizon, playlist));
        Assert.Equal(images[1], Applications.ReadComposition(item.Application, item.Settings)!.Doc.Els[1].Media);
    }

    [Fact]
    public async Task A_template_is_kept_for_the_company_and_another_company_neither_sees_it_nor_saves_in_its_lists()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await host.VerifiedAccountAsync(Other, "Atlas");
        var owner = await host.SignedInClientAsync(Owner);
        var other = await host.SignedInClientAsync(Other);
        var playlist = await CreateAsync(owner, "Accueil");
        var otherList = await CreateAsync(other, "Atlas");

        var template = await PutAsync(owner, $"/playlists/{playlist}/compositions/new", "/playlists/compositions/templates", new { name = "Accueil Siège", doc = JsonNode.Parse(Page()) });
        var nameless = await PutAsync(owner, $"/playlists/{playlist}/compositions/new", "/playlists/compositions/templates", new { name = "", doc = JsonNode.Parse(Page()) });
        var intruder = await PutAsync(other, $"/playlists/{otherList}/compositions/new", $"/playlists/{playlist}/compositions/new",
            new { version = 1, name = "Composition 1", doc = JsonNode.Parse(Page()) });
        var mine = await PageAsync(owner, $"/playlists/{playlist}/compositions/new");
        var theirs = await PageAsync(other, $"/playlists/{otherList}/compositions/new");

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.BadRequest, HttpStatusCode.NotFound), (template.StatusCode, nameless.StatusCode, intruder.StatusCode));
        Assert.Contains("\"name\":\"Accueil Si\\u00E8ge\"", mine, StringComparison.Ordinal);
        Assert.DoesNotContain("Accueil Si", theirs, StringComparison.Ordinal);
        Assert.Empty(await ItemsAsync(host, horizon, playlist));
        Assert.Equal(1, await InPlaylistsAsync(host, horizon, db => db.Templates.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task A_reader_sees_the_preview_and_cannot_open_the_composer_nor_save()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Reader, "Paul"), MemberRole.Viewer);
        var owner = await host.SignedInClientAsync(Owner);
        var reader = await host.SignedInClientAsync(Reader);
        var playlist = await CreateAsync(owner, "Accueil");
        var saved = await (await SaveAsync(owner, playlist, "new", await VersionAsync(host, horizon, playlist), "Composition 1", Page()))
            .Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken);
        var content = saved!["contentId"]!.GetValue<string>();

        var opened = await reader.GetAsync(new Uri($"/playlists/{playlist}/compositions/{content}", UriKind.Relative), TestContext.Current.CancellationToken);
        var preview = await PageAsync(reader, $"/playlists/{playlist}?content={content}");
        var token = await AccountsHost.FormTokenAsync(reader, "/playlists");
        using var put = new HttpRequestMessage(HttpMethod.Put, new Uri($"/playlists/{playlist}/compositions/{content}", UriKind.Relative))
        {
            Content = JsonContent.Create(new { version = 1, name = "Lecteur", doc = JsonNode.Parse(Page()) }),
        };
        put.Headers.Add("RequestVerificationToken", token);
        var refused = await reader.SendAsync(put, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, opened.StatusCode);
        Assert.Equal($"/playlists/{playlist}?content={content}", opened.Headers.Location?.PathAndQuery);
        Assert.Contains("data-testid=\"composition-preview\"", preview, StringComparison.Ordinal);
        Assert.Contains("Seuls les éditeurs modifient une composition.", preview, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
    }

    [Fact]
    public async Task A_save_without_the_antiforgery_token_is_refused()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        var playlist = await CreateAsync(owner, "Accueil");

        var response = await owner.PutAsJsonAsync(new Uri($"/playlists/{playlist}/compositions/new", UriKind.Relative),
            new { version = 1, name = "Composition 1", doc = JsonNode.Parse(Page()) }, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static Task<HttpResponseMessage> SaveAsync(HttpClient client, Guid playlist, string content, string version, string name, string page, int? at = null) =>
        PutAsync(client, $"/playlists/{playlist}/compositions/new", $"/playlists/{playlist}/compositions/{content}",
            new { version = uint.Parse(version, System.Globalization.CultureInfo.InvariantCulture), name, doc = JsonNode.Parse(page), at });

    /// <summary>A PUT of the composer, with the token of the page it was opened from.</summary>
    private static async Task<HttpResponseMessage> PutAsync(HttpClient client, string from, string path, object body)
    {
        var token = await AccountsHost.FormTokenAsync(client, from);
        using var request = new HttpRequestMessage(HttpMethod.Put, new Uri(path, UriKind.Relative))
        {
            Content = new StringContent(JsonSerializer.Serialize(body), System.Text.Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("RequestVerificationToken", token);
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
