using Linkivi.Integration.Tests.Accounts;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.CompositionSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.SceneSteps;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>A composition at the format of a part of a scene (compositions.md, rules 2 bis to 2 quater).</summary>
public class ScenePartCompositionTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task A_composition_made_for_an_empty_part_opens_at_its_format_and_plays_there_in_a_new_list()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var (welcome, _) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "a.png");
        await CreateSceneAsync(owner, "Accueil", "TwoThirdsThird", "Landscape", [welcome, null]);
        var scene = await SceneAsync(host, horizon, "Accueil");

        var window = await PageAsync(owner, $"/scenes?open={scene}");
        var composer = await PageAsync(owner, $"/compositions/new?scene={scene}&part=2");
        var saved = await PutAsync(owner, "/compositions/new", "/compositions/new",
            new { version = 0, name = "Portes ouvertes", doc = System.Text.Json.Nodes.JsonNode.Parse(Page(w: 639, h: 1080)), sceneId = scene, part = 1 });
        saved.EnsureSuccessStatusCode();
        var part2 = await InScreensAsync(host, horizon, db => db.Scenes.Where(s => s.Id == scene).Select(s => s.Part2).SingleAsync(TestContext.Current.CancellationToken));
        var list = await PlaylistAsync(host, horizon, part2!.Value);
        var items = await ItemsAsync(host, horizon, part2.Value);
        var made = (await LibraryAsync(host, horizon)).Single(c => c.Name == "Portes ouvertes");

        Assert.Matches($"href=\"/compositions/new\\?scene={scene}&(amp;)?part=2\" data-scene-compose=\"2\"", window);
        Assert.Contains("Créer une composition", window, StringComparison.Ordinal);
        Assert.Contains("Ajouter une composition", window, StringComparison.Ordinal);
        Assert.Contains("\"size\":{\"w\":639,\"h\":1080}", composer, StringComparison.Ordinal);
        Assert.Contains($"\"back\":\"/scenes?open={scene}\"", composer, StringComparison.Ordinal);
        Assert.Equal("Accueil · partie 2", list.Name);
        Assert.Equal(made.Id, CompositionOf(Assert.Single(items)));
    }

    [Fact]
    public async Task A_composition_of_another_shape_is_flagged_and_a_copy_at_the_part_format_replaces_it_in_that_list_only()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var (infos, _) = await PublishedPlaylistAsync(host, owner, horizon, "Infos", "a.png");
        var other = await CreateAsync(owner, "Siège");
        var (hours, _) = await CreatedAsync(owner, "Nouveaux horaires", Page(), infos);
        await CreatedAsync(owner, "Nouveaux horaires", Page(), other);
        var (fits, _) = await CreatedAsync(owner, "Presque", Page(w: 1000, h: 1080), infos);
        await CreateSceneAsync(owner, "Accueil", "Halves", "Landscape", [infos, null]);
        var scene = await SceneAsync(host, horizon, "Accueil");

        var window = await PageAsync(owner, $"/scenes?open={scene}");
        var row = await PageAsync(owner, $"/playlists/{infos}");
        var composer = await PageAsync(owner, $"/compositions/new?from={hours}&scene={scene}&part=1&playlist={infos}");
        var copied = await PutAsync(owner, "/compositions/new", "/compositions/new",
            new { version = 0, name = "Nouveaux horaires (Colonne moitié)", doc = System.Text.Json.Nodes.JsonNode.Parse(Page(w: 958, h: 1080)), playlistId = infos, replaces = hours });
        copied.EnsureSuccessStatusCode();
        var copy = (await LibraryAsync(host, horizon)).Single(c => c.Name == "Nouveaux horaires (Colonne moitié)");
        var inInfos = (await ItemsAsync(host, horizon, infos)).Select(CompositionOf).OfType<Guid>().ToList();
        var inOther = (await ItemsAsync(host, horizon, other)).Select(CompositionOf).OfType<Guid>().ToList();
        var after = await PageAsync(owner, $"/scenes?open={scene}");

        Assert.Contains("Forme différente", window, StringComparison.Ordinal);
        Assert.Contains($"data-odd-copy=\"{hours}\"", window, StringComparison.Ordinal);
        Assert.DoesNotContain($"data-odd-copy=\"{fits}\"", window, StringComparison.Ordinal);
        Assert.Contains($"data-odd-copy=\"{hours}\"", row, StringComparison.Ordinal);
        Assert.Contains("\"copy\":true", composer, StringComparison.Ordinal);
        Assert.Contains("Nouveaux horaires (Colonne moitié)", composer, StringComparison.Ordinal);
        Assert.Contains($"\"replaces\":\"{hours}\"", composer, StringComparison.Ordinal);
        Assert.Equal([copy.Id, fits], inInfos);
        Assert.Single(inOther);
        Assert.NotEqual(copy.Id, inOther[0]);
        Assert.DoesNotContain("Forme différente", after, StringComparison.Ordinal);
    }
}
