using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Media.Contracts;
using Linkivi.Modularity;
using Linkivi.Organizations.Contracts;
using Linkivi.Playlists;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.CompositionSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>The media of a composition, its templates, and who may see or change it (compositions.md, rules 21, 25 to 28).</summary>
public class CompositionRightsTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Reader = "paul@horizon-sa.test";
    private const string Other = "lea@atlas.test";

    [Fact]
    public async Task A_media_on_the_page_is_protected_even_outside_any_list_and_reaches_the_player_with_its_address()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var owner = await host.SignedInClientAsync(Owner);
        var images = await ImagesAsync(host, owner, horizon, "Façade", "Jardin");
        var playlist = await CreateAsync(owner, "Accueil");
        await CreatedAsync(owner, "Offre", Page(images[1]));
        await CreatedAsync(owner, "Composition 1", Page(images[0]), playlist);
        var (_, token) = await PairAsync(host, owner, "Accueil 1", accueil, playlist);
        await PublishAsync(host, horizon, playlist);

        var dialog = await PageAsync(owner, $"/media?delete={images[1]}");
        var state = await StateAsync(Device(host, token));
        var shown = Assert.Single(state.Images);
        var page = JsonNode.Parse(shown.Composition!)!;
        var address = page["els"]![1]!["src"]!.GetValue<string>();
        var file = await Device(host, token).GetAsync(new Uri(address, UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Contains("« Jardin » est utilisée", dialog, StringComparison.Ordinal);
        Assert.Contains("Offre", dialog, StringComparison.Ordinal);
        Assert.Equal([address], shown.Media);
        Assert.Equal($"/api/player/v1/media/{images[0]}", address);
        Assert.Equal(HttpStatusCode.OK, file.StatusCode);
    }

    [Fact]
    public async Task An_image_retouched_replaces_the_original_in_the_library_and_the_lists_wait_for_publish()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var images = await ImagesAsync(host, owner, horizon, "Façade", "Façade retouchée");
        var playlist = await CreateAsync(owner, "Accueil");
        await CreatedAsync(owner, "Composition 1", Page(images[0]), playlist);
        await PublishAsync(host, horizon, playlist);
        var before = (await PlaylistAsync(host, horizon, playlist)).DraftRevision;

        await using (var scope = host.Request())
        {
            scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(horizon);
            foreach (var usage in scope.ServiceProvider.GetServices<IMediaUsage>())
            {
                await usage.ReplaceAsync(images[0], images[1], TestContext.Current.CancellationToken);
            }
        }

        var saved = Assert.Single(await LibraryAsync(host, horizon));
        Assert.Equal(images[1], Applications.ReadDocument(saved.Document).Els[1].Media);
        Assert.Equal(before + 1, (await PlaylistAsync(host, horizon, playlist)).DraftRevision);
    }

    [Fact]
    public async Task Another_company_neither_sees_nor_changes_the_compositions_nor_the_templates()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await host.VerifiedAccountAsync(Other, "Atlas");
        var owner = await host.SignedInClientAsync(Owner);
        var other = await host.SignedInClientAsync(Other);
        var otherList = await CreateAsync(other, "Atlas");
        var (id, version) = await CreatedAsync(owner, "Accueil visiteurs", Page());

        var template = await PutAsync(owner, "/compositions/new", "/compositions/templates", new { name = "Accueil Siège", doc = JsonNode.Parse(Page()) });
        var nameless = await PutAsync(owner, "/compositions/new", "/compositions/templates", new { name = "", doc = JsonNode.Parse(Page()) });
        var intruder = await SaveAsync(other, id.ToString(), version, "Pris", Page());
        var added = await PostAsync(other, $"/playlists/{otherList}?add=composition", "add-composition", ("CompositionId", id.ToString()));
        var mine = await PageAsync(owner, "/compositions/new");
        var theirs = await PageAsync(other, "/compositions/new");
        var theirLibrary = await PageAsync(other, "/compositions");
        var theirPicker = await PageAsync(other, $"/playlists/{otherList}?add=composition");

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.BadRequest, HttpStatusCode.NotFound), (template.StatusCode, nameless.StatusCode, intruder.StatusCode));
        Assert.Contains("\"name\":\"Accueil Si\\u00E8ge\"", mine, StringComparison.Ordinal);
        Assert.DoesNotContain("Accueil Si", theirs, StringComparison.Ordinal);
        Assert.DoesNotContain("Accueil visiteurs", theirLibrary, StringComparison.Ordinal);
        Assert.DoesNotContain("Accueil visiteurs", theirPicker, StringComparison.Ordinal);
        Assert.Contains("Aucune composition pour l'instant", theirLibrary, StringComparison.Ordinal);
        Assert.NotEqual(HttpStatusCode.Redirect, added.StatusCode);
        Assert.Empty(await ItemsAsync(host, horizon, otherList));
        Assert.Equal("Accueil visiteurs", Assert.Single(await LibraryAsync(host, horizon)).Name);
        Assert.Equal(1, await InPlaylistsAsync(host, horizon, db => db.Templates.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task A_reader_sees_the_compositions_and_their_preview_and_cannot_open_the_composer_nor_save()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Reader, "Paul"), MemberRole.Viewer);
        var owner = await host.SignedInClientAsync(Owner);
        var reader = await host.SignedInClientAsync(Reader);
        var (id, version) = await CreatedAsync(owner, "Accueil visiteurs", Page());

        var opened = await reader.GetAsync(new Uri($"/compositions/{id}", UriKind.Relative), TestContext.Current.CancellationToken);
        var library = await PageAsync(reader, "/compositions");
        var preview = await PageAsync(reader, $"/compositions?preview={id}");
        var token = await AccountsHost.FormTokenAsync(reader, "/compositions");
        using var put = new HttpRequestMessage(HttpMethod.Put, new Uri($"/compositions/{id}", UriKind.Relative))
        {
            Content = JsonContent.Create(new { version, name = "Lecteur", doc = JsonNode.Parse(Page()) }),
        };
        put.Headers.Add("RequestVerificationToken", token);
        var refused = await reader.SendAsync(put, TestContext.Current.CancellationToken);
        var deleted = await PostAsync(reader, $"/compositions?delete={id}", "delete-composition");

        Assert.Equal(HttpStatusCode.Redirect, opened.StatusCode);
        Assert.Equal($"/compositions?preview={id}", opened.Headers.Location?.PathAndQuery);
        Assert.Contains("Accueil visiteurs", library, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/compositions/new\"", library, StringComparison.Ordinal);
        Assert.DoesNotContain("data-testid=\"composition-card\"><a class=\"comp-thumb\" href=\"/compositions/", library, StringComparison.Ordinal);
        Assert.Contains("data-testid=\"composition-preview\"", preview, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.NotEqual(HttpStatusCode.Redirect, deleted.StatusCode);
        Assert.Single(await LibraryAsync(host, horizon));
    }

    [Fact]
    public async Task A_save_without_the_antiforgery_token_is_refused()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);

        var response = await owner.PutAsJsonAsync(new Uri("/compositions/new", UriKind.Relative),
            new { version = 0, name = "Composition 1", doc = JsonNode.Parse(Page()) }, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
