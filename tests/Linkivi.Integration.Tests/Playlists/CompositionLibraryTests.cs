using System.Net;
using System.Text.Json.Nodes;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Playlists;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.CompositionSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>The compositions of the company, outside the lists (compositions.md, rules 1 to 1 septies, 18 to 20; ADR 0022, amendment).</summary>
public class CompositionLibraryTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task A_composition_is_made_outside_any_list_then_changed_and_a_stale_or_lost_save_is_refused()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var composer = await PageAsync(owner, "/compositions/new");

        var (id, version) = await CreatedAsync(owner, "Composition 1", Page());
        var changed = await SaveAsync(owner, id.ToString(), version, "Accueil du matin", Page(title: "Bonjour"));
        var stale = await SaveAsync(owner, id.ToString(), version, "Trop tard", Page());
        var gone = await SaveAsync(owner, Guid.NewGuid().ToString(), 1, "Perdue", Page());
        var nameless = await SaveAsync(owner, id.ToString(), version, " ", Page());
        var opened = await PageAsync(owner, $"/compositions/{id}");
        var library = await PageAsync(owner, "/compositions");

        Assert.Contains("\"name\":\"Composition 1\"", composer, StringComparison.Ordinal);
        Assert.Contains("\"back\":\"/compositions\"", composer, StringComparison.Ordinal);
        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.Conflict, HttpStatusCode.NotFound, HttpStatusCode.BadRequest),
            (changed.StatusCode, stale.StatusCode, gone.StatusCode, nameless.StatusCode));
        var saved = Assert.Single(await LibraryAsync(host, horizon));
        Assert.Equal(("Accueil du matin", "Bonjour"), (saved.Name, Applications.ReadDocument(saved.Document).Els[0].Text));
        Assert.Contains("\"usedIn\":[]", opened, StringComparison.Ordinal);
        Assert.Contains("Accueil du matin", library, StringComparison.Ordinal);
        Assert.Contains("Dans aucune liste", library, StringComparison.Ordinal);
        Assert.Contains($"href=\"/compositions/{id}\"", library, StringComparison.Ordinal);
    }

    [Fact]
    public async Task One_composition_in_two_lists_is_the_same_and_a_change_waits_for_publish_in_both()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var owner = await host.SignedInClientAsync(Owner);
        var (hall, _) = await PublishedPlaylistAsync(host, owner, horizon, "Hall", "Façade", "Jardin");
        var siege = await CreateAsync(owner, "Siège");

        var (id, version) = await CreatedAsync(owner, "Accueil visiteurs", Page(), hall, at: 1);
        var picked = await PostAsync(owner, $"/playlists/{siege}?add=composition", "add-composition", ("CompositionId", id.ToString()));
        var nothing = await PostAsync(owner, $"/playlists/{siege}?add=composition", "add-composition");
        await PublishAsync(host, horizon, hall);
        await PublishAsync(host, horizon, siege);
        var (_, token) = await PairAsync(host, owner, "Accueil 1", accueil, hall);
        var before = (await PlaylistAsync(host, horizon, hall), await PlaylistAsync(host, horizon, siege));
        var changed = await SaveAsync(owner, id.ToString(), version, "Accueil visiteurs", Page(title: "Bonjour"));
        var waiting = await StateAsync(Device(host, token));
        var after = (await PlaylistAsync(host, horizon, hall), await PlaylistAsync(host, horizon, siege));
        await PublishAsync(host, horizon, hall);
        var published = await StateAsync(Device(host, token));
        var list = await PageAsync(owner, $"/playlists/{hall}");
        var composer = await PageAsync(owner, $"/compositions/{id}?playlist={hall}");

        Assert.Equal(HttpStatusCode.Redirect, picked.StatusCode);
        Assert.Equal($"/playlists/{siege}?done=Added", picked.Headers.Location?.PathAndQuery);
        Assert.Contains("Choisissez une composition.", await nothing.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
        var items = await ItemsAsync(host, horizon, hall);
        Assert.Equal([Applications.Image, Applications.Composition, Applications.Image], items.Select(i => i.Application));
        Assert.Equal(id, CompositionOf(items[1]));
        Assert.Equal(id, CompositionOf(Assert.Single(await ItemsAsync(host, horizon, siege))));
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.Equal(before.Item1.DraftRevision + 1, after.Item1.DraftRevision);
        Assert.Equal(before.Item2.DraftRevision + 1, after.Item2.DraftRevision);
        Assert.Equal("Bienvenue chez Horizon SA", Text(waiting));
        Assert.Equal("Bonjour", Text(published));
        Assert.Contains("aussi dans Siège", list, StringComparison.Ordinal);
        Assert.Contains($"href=\"/compositions/{id}?playlist={hall}\"", list, StringComparison.Ordinal);
        Assert.Contains("\"usedIn\":[\"Hall\",\"Si\\u00E8ge\"]", composer, StringComparison.Ordinal);
        Assert.Contains($"\"back\":\"/playlists/{hall}\"", composer, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Deleting_a_used_composition_names_its_lists_and_takes_it_out_of_them()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var (hall, _) = await PublishedPlaylistAsync(host, owner, horizon, "Hall", "Façade", "Jardin");
        var (id, _) = await CreatedAsync(owner, "Accueil visiteurs", Page(), hall, at: 1);
        var free = (await CreatedAsync(owner, "Offre", Page())).Id;

        var dialog = await PageAsync(owner, $"/compositions?delete={id}");
        var deleted = await PostAsync(owner, $"/compositions?delete={id}", "delete-composition");
        var duplicated = await PostAsync(owner, "/compositions", "composition-act", ("duplicate", free.ToString()));
        var added = await PostAsync(owner, $"/compositions?addto={free}", "add-composition", ("List", hall.ToString()));
        var done = await PageAsync(owner, $"/compositions?done=Added&to={hall}");

        Assert.Contains("Elle est dans 1 liste : Hall.", dialog, StringComparison.Ordinal);
        Assert.Equal(("/compositions?done=Deleted", "/compositions?done=Duplicated", $"/compositions?done=Added&to={hall}"),
            (deleted.Headers.Location?.PathAndQuery, duplicated.Headers.Location?.PathAndQuery, added.Headers.Location?.PathAndQuery));
        Assert.Equal(["Offre", "Copie de Offre"], (await LibraryAsync(host, horizon)).Select(c => c.Name));
        var items = await ItemsAsync(host, horizon, hall);
        Assert.Equal([Applications.Image, Applications.Image, Applications.Composition], items.Select(i => i.Application));
        Assert.Equal([0, 1, 2], items.Select(i => i.Position));
        Assert.Equal(free, CompositionOf(items[2]));
        Assert.Contains("Composition ajoutée à « Hall ».", done, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_list_published_before_the_composition_was_deleted_keeps_showing_it_until_the_next_publish()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var owner = await host.SignedInClientAsync(Owner);
        var hall = await CreateAsync(owner, "Hall");
        var (id, _) = await CreatedAsync(owner, "Accueil visiteurs", Page(), hall);
        var (_, token) = await PairAsync(host, owner, "Accueil 1", accueil, hall);
        await PublishAsync(host, horizon, hall);

        await PostAsync(owner, $"/compositions?delete={id}", "delete-composition");
        var kept = await StateAsync(Device(host, token));
        await PublishAsync(host, horizon, hall);
        var emptied = await StateAsync(Device(host, token));

        Assert.Equal("Bienvenue chez Horizon SA", Text(kept));
        Assert.Empty(emptied.Images);
    }

    private static string Text(Linkivi.Screens.Player.PlayerState state) =>
        JsonNode.Parse(Assert.Single(state.Images, i => i.Composition is not null).Composition!)!["els"]![0]!["text"]!.GetValue<string>();
}
