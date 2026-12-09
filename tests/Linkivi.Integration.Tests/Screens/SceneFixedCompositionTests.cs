using Linkivi.Integration.Tests.Accounts;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.CompositionSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.SceneSteps;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>A fixed part showing a composition (scenes.md, rule 7 bis; compositions.md, rule 2 ter).</summary>
public class SceneFixedCompositionTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task A_fixed_part_shows_a_composition_all_the_time_and_keeps_it_from_being_deleted()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (welcome, _) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "a.png");
        var (hall, token) = await PairAsync(host, owner, "Hall", zone, welcome);
        var (offer, _) = await CreatedAsync(owner, "Offre du mois", Page(w: 639, h: 1080));

        await CreateSceneAsync(owner, "Accueil Siège", "TwoThirdsThird", "Landscape", [welcome], ("Input.Part2", $"composition:{offer}"));
        var scene = await SceneAsync(host, horizon, "Accueil Siège");
        var window = await PageAsync(owner, $"/scenes?open={scene}");
        await ShowSceneAsync(host, owner, horizon, hall, "Hall", zone, scene);
        await PublishScreensAsync(owner);
        var state = await StateAsync(Device(host, token));
        var dialog = await PageAsync(owner, $"/compositions?delete={offer}");
        await PostAsync(owner, $"/compositions?delete={offer}", "delete-composition");

        var stored = await InScreensAsync(host, horizon, db => db.Scenes.Where(s => s.Id == scene)
            .Select(s => new { s.Fixed2, s.FixedComposition2 }).SingleAsync(TestContext.Current.CancellationToken));
        Assert.Equal((offer, true), (stored.Fixed2, stored.FixedComposition2));
        Assert.Contains("Compositions", window, StringComparison.Ordinal);
        Assert.Contains($"value=\"composition:{offer}\" selected", window, StringComparison.Ordinal);
        Assert.Contains($"href=\"/compositions/new?scene={scene}&part=2&fixed=true\"", window.Replace("&amp;", "&", StringComparison.Ordinal), StringComparison.Ordinal);
        var shown = Assert.Single(state.Parts![1].Images);
        Assert.NotNull(shown.Composition);
        Assert.Equal(3600, shown.DurationSeconds);
        Assert.Contains("partie fixe dans la scène « Accueil Siège »", dialog, StringComparison.Ordinal);
        Assert.Contains(await LibraryAsync(host, horizon), c => c.Id == offer);
    }

    [Fact]
    public async Task A_composition_created_from_a_fixed_part_takes_the_place_of_its_content()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var (welcome, _) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "a.png");
        var logo = (await ImagesAsync(host, owner, horizon, "Logo"))[0];
        await CreateSceneAsync(owner, "Accueil", "TwoThirdsThird", "Landscape", [welcome], ("Input.Part2", $"media:{logo}"));
        var scene = await SceneAsync(host, horizon, "Accueil");

        var composer = await PageAsync(owner, $"/compositions/new?scene={scene}&part=2&fixed=true");
        var saved = await PutAsync(owner, "/compositions/new", "/compositions/new",
            new { version = 0, name = "Plan d'accès", doc = System.Text.Json.Nodes.JsonNode.Parse(Page(w: 639, h: 1080)), sceneId = scene, part = 1, @fixed = true });
        saved.EnsureSuccessStatusCode();
        var made = (await LibraryAsync(host, horizon)).Single(c => c.Name == "Plan d'accès");
        var stored = await InScreensAsync(host, horizon, db => db.Scenes.Where(s => s.Id == scene)
            .Select(s => new { s.Part2, s.Fixed2, s.FixedComposition2 }).SingleAsync(TestContext.Current.CancellationToken));

        Assert.Contains("\"fixedPart\":true", composer, StringComparison.Ordinal);
        Assert.Contains("\"size\":{\"w\":639,\"h\":1080}", composer, StringComparison.Ordinal);
        Assert.Equal((null, made.Id, true), (stored.Part2, stored.Fixed2, stored.FixedComposition2));
    }
}
