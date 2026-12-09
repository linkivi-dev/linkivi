using Linkivi.Integration.Tests.Accounts;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Playlists.PlaylistSteps;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using static Linkivi.Integration.Tests.Screens.SceneSteps;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>A fixed part, « Dupliquer », and a scene played as a content of a playlist without loops (scenes.md, rules 4 bis, 7 bis, 7 ter, 18).</summary>
public class SceneContentTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task A_fixed_part_shows_its_media_all_the_time_and_keeps_it_from_being_deleted()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (welcome, _) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "a.png");
        var logo = (await ImagesAsync(host, owner, horizon, "Logo"))[0];
        var (hall, token) = await PairAsync(host, owner, "Hall", zone, welcome);

        var created = await CreateSceneAsync(owner, "Accueil Siège", "TwoThirdsThird", "Landscape", [welcome], ("Input.Part2", $"media:{logo}"));
        var scene = await SceneAsync(host, horizon, "Accueil Siège");
        var window = await PageAsync(owner, $"/scenes?open={scene}");
        await ShowSceneAsync(host, owner, horizon, hall, "Hall", zone, scene);
        await PublishScreensAsync(owner);
        var state = await StateAsync(Device(host, token));
        var file = await Device(host, token).GetAsync(state.Parts![1].Images[0].Url, TestContext.Current.CancellationToken);
        var media = await PageAsync(owner, $"/media?delete={logo}");

        Assert.Equal("/scenes?done=Created", created.Headers.Location?.PathAndQuery);
        Assert.Equal(logo, await InScreensAsync(host, horizon, db => db.Scenes.Where(s => s.Id == scene).Select(s => s.Fixed2).SingleAsync(TestContext.Current.CancellationToken)));
        Assert.Contains($"value=\"media:{logo}\" selected", window, StringComparison.Ordinal);
        Assert.Equal(3600, Assert.Single(state.Parts[1].Images).DurationSeconds);
        Assert.Contains(logo.ToString(), state.Parts[1].Images[0].Url, StringComparison.Ordinal);
        Assert.True(file.IsSuccessStatusCode);
        Assert.Contains("Accueil Siège", media, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Dupliquer_copies_the_layout_parts_and_widgets_but_no_screen()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (welcome, _) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "a.png");
        var (hall, _) = await PairAsync(host, owner, "Hall", zone, welcome);
        await WidgetSwitchAsync(owner, "Clock", true);
        await CreateSceneAsync(owner, "Accueil", "Halves", "Landscape", [welcome, null], ("Input.W.Shown", "Clock"), ("Input.W.Clock.On", "true"), ("Input.W.Clock.Place", "TopLeft"));
        var scene = await SceneAsync(host, horizon, "Accueil");
        await ShowSceneAsync(host, owner, horizon, hall, "Hall", zone, scene);

        var duplicated = await PostAsync(owner, $"/scenes?open={scene}", "scene-duplicate");
        var copy = await SceneAsync(host, horizon, "Accueil (copie)");
        var page = await PageAsync(owner, duplicated.Headers.Location!.PathAndQuery);

        Assert.Equal($"/scenes?open={copy}&done=Duplicated", duplicated.Headers.Location?.PathAndQuery);
        Assert.Contains("Scène dupliquée.", page, StringComparison.Ordinal);
        Assert.Equal(welcome, await InScreensAsync(host, horizon, db => db.Scenes.Where(s => s.Id == copy).Select(s => s.Part1).SingleAsync(TestContext.Current.CancellationToken)));
        Assert.Equal(1, await InScreensAsync(host, horizon, db => db.PlacedWidgets.CountAsync(w => w.SceneId == copy, TestContext.Current.CancellationToken)));
        Assert.Equal(0, await InScreensAsync(host, horizon, db => db.Screens.CountAsync(s => s.SceneId == copy, TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task A_scene_in_a_playlist_plays_for_its_duration_and_no_loop_is_allowed()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (welcome, _) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "a.png");
        var (news, newsImages) = await PublishedPlaylistAsync(host, owner, horizon, "Infos", "b.png");
        var (hall, token) = await PairAsync(host, owner, "Hall", zone, welcome);
        await CreateSceneAsync(owner, "Partagé", "Halves", parts: [news, null]);
        var scene = await SceneAsync(host, horizon, "Partagé");

        var picker = await PageAsync(owner, $"/playlists/{welcome}?add=scene");
        var added = await PostAsync(owner, $"/playlists/{welcome}?add=scene", "add-scene", ("SceneId", scene.ToString()));
        var list = await PageAsync(owner, $"/playlists/{welcome}");
        await PublishScreensAsync(owner);
        var state = await StateAsync(Device(host, token));
        var loopPart = await TextAsync(await CreateSceneAsync(owner, "Boucle", "Halves", parts: [welcome, null]));
        var loopList = await TextAsync(await PostAsync(owner, $"/playlists/{news}?add=scene", "add-scene", ("SceneId", scene.ToString())));
        var window = await PageAsync(owner, "/scenes?new=true");
        var delete = await TextAsync(await DeleteSceneAsync(owner, scene));

        Assert.Contains("Partagé", picker, StringComparison.Ordinal);
        Assert.Equal($"/playlists/{welcome}?done=Added", added.Headers.Location?.PathAndQuery);
        Assert.Contains("Partagé", list, StringComparison.Ordinal);
        var played = Assert.Single(state.Images, i => i.Scene is not null);
        Assert.Equal(10, played.DurationSeconds);
        Assert.Equal("columns", played.Scene!.Split);
        Assert.Equal([1, 1], played.Scene.Parts.Select(p => p.Weight));
        Assert.Contains(newsImages[0].ToString(), played.Scene.Parts[0].Images[0].Url, StringComparison.Ordinal);
        Assert.Contains("« Bienvenue » contient une scène : elle ne peut pas passer dans une partie.", loopPart, StringComparison.Ordinal);
        Assert.Contains("Cette liste est jouée dans une partie de la scène « Partagé » : elle ne peut pas contenir de scène.", loopList, StringComparison.Ordinal);
        Assert.DoesNotContain($"<option value=\"{welcome}\"", window, StringComparison.Ordinal);
        Assert.Contains("« Partagé » est diffusée, programmée ou dans une liste : Bienvenue.", delete, StringComparison.Ordinal);
    }
}
