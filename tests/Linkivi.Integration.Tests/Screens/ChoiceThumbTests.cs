using Linkivi.Integration.Tests.Accounts;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.CompositionSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.SceneSteps;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>The choosers of playlists, media, compositions and scenes show a picture of each choice (interface.md, rules 13 to 16).</summary>
public class ChoiceThumbTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task Each_choice_of_a_scene_a_screen_and_a_schedule_carries_its_picture()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (welcome, images) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "a.png", "b.png");
        var empty = await CreateAsync(owner, "Vide");
        var logo = (await ImagesAsync(host, owner, horizon, "Logo"))[0];
        var (offer, _) = await CreatedAsync(owner, "Offre du mois", Page(w: 639, h: 1080));
        var (hall, _) = await PairAsync(host, owner, "Hall", zone, welcome);
        await CreateSceneAsync(owner, "Accueil Siège", "TwoThirdsThird", "Landscape", [welcome], ("Input.Part2", $"media:{logo}"));

        var scene = await PageAsync(owner, "/scenes?new=true");
        var screen = await PageAsync(owner, $"/screens?open={hall}");
        var schedule = await PageAsync(owner, "/schedules?new=true");

        Assert.Contains($"<option value=\"{welcome}\" data-thumb=\"/media/{images[0]}/thumbnail\" data-hint=\"2 contenus\">Bienvenue</option>", scene, StringComparison.Ordinal);
        Assert.Contains($"<option value=\"{empty}\" data-hint=\"Aucun contenu\">Vide</option>", scene, StringComparison.Ordinal);
        Assert.Contains($"value=\"media:{logo}\" data-thumb=\"/media/{logo}/thumbnail\"", scene, StringComparison.Ordinal);
        Assert.Contains($"value=\"composition:{offer}\" data-thumb-page=\"{{", scene, StringComparison.Ordinal);
        Assert.Contains("class=\"select-rich select-tabs\"", scene, StringComparison.Ordinal);
        Assert.Contains($"data-thumb-weights=\"2,1\" data-thumb-parts=\"/media/{images[0]}/thumbnail /media/{logo}/thumbnail\">Accueil Siège</option>", screen, StringComparison.Ordinal);
        Assert.Contains($"value=\"{welcome}\" selected data-thumb=\"/media/{images[0]}/thumbnail\"", screen, StringComparison.Ordinal);
        Assert.Contains($"data-thumb=\"/media/{images[0]}/thumbnail\" data-hint=\"2 contenus\">Bienvenue</option>", schedule, StringComparison.Ordinal);
        Assert.Contains("id=\"schedule-playlist\" name=\"playlist\" class=\"select-rich", schedule, StringComparison.Ordinal);
    }
}
