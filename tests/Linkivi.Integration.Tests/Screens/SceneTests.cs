using Linkivi.Integration.Tests.Accounts;
using static Linkivi.Integration.Tests.Screens.ScreenPairingTests;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.SceneSteps;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Screens;

/// <summary>Scenes: when they show, split in parts, shown on screens and read by the player (scenes.md; ADR 0027).</summary>
public class SceneTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Paul = "paul@atlas.test";

    [Fact]
    public async Task Scenes_show_only_with_a_widget_or_the_split_application()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);

        var hidden = await PageAsync(owner, "/scenes");
        var menuHidden = await PageAsync(owner, "/playlists");
        var refused = await CreateSceneAsync(owner, "Accueil", "Full");
        await WidgetSwitchAsync(owner, "Clock", true);
        var withWidget = await PageAsync(owner, "/scenes?new=true");
        await WidgetSwitchAsync(owner, "Clock", false);
        var notInstalled = await PageAsync(owner, "/settings/apps");
        var switchedBefore = await SplitSwitchAsync(owner, true);
        var stillHidden = await PageAsync(owner, "/scenes");
        var installed = await SplitAsync(owner, true);
        var withSplit = await PageAsync(owner, "/scenes?new=true");
        var apps = await PageAsync(owner, "/settings/apps");
        var storeSheet = await PageAsync(owner, "/settings/apps?add=true&app=Split");
        var off = await SplitSwitchAsync(owner, false);
        var hiddenWhenOff = await PageAsync(owner, "/scenes");
        await SplitSwitchAsync(owner, true);
        var shownAgain = await PageAsync(owner, "/scenes");
        var uninstalled = await SplitAsync(owner, false);
        var hiddenWhenUninstalled = await PageAsync(owner, "/scenes");

        Assert.Contains("Les scènes apparaissent dès qu’un widget", hidden, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/scenes\"", menuHidden, StringComparison.Ordinal);
        Assert.NotEqual(System.Net.HttpStatusCode.Redirect, refused.StatusCode);
        Assert.Contains("href=\"/scenes\"", withWidget, StringComparison.Ordinal);
        Assert.Contains("value=\"Full\"", withWidget, StringComparison.Ordinal);
        Assert.DoesNotContain("value=\"Halves\"", withWidget, StringComparison.Ordinal);
        Assert.DoesNotContain("Installez « Découpage d’écran »", withWidget, StringComparison.Ordinal);
        Assert.DoesNotContain("Découpage d’écran", notInstalled, StringComparison.Ordinal);
        Assert.NotEqual(System.Net.HttpStatusCode.Redirect, switchedBefore.StatusCode);
        Assert.Contains("Les scènes apparaissent dès qu’un widget", stillHidden, StringComparison.Ordinal);
        Assert.Equal("/settings/apps?add=true&app=Split&done=install&of=screen-split", installed.Headers.Location?.PathAndQuery);
        Assert.Contains("value=\"Thirds\"", withSplit, StringComparison.Ordinal);
        Assert.Contains("value=\"Scène 1\"", withSplit, StringComparison.Ordinal);
        Assert.DoesNotContain("Désinstaller", apps, StringComparison.Ordinal);
        Assert.Contains("Désinstaller", storeSheet, StringComparison.Ordinal);
        Assert.Contains("Découpage d’écran activée", apps, StringComparison.Ordinal);
        Assert.Equal("/settings/apps?done=off&app=screen-split", off.Headers.Location?.PathAndQuery);
        Assert.Contains("Les scènes apparaissent dès qu’un widget", hiddenWhenOff, StringComparison.Ordinal);
        Assert.DoesNotContain("Les scènes apparaissent dès qu’un widget", shownAgain, StringComparison.Ordinal);
        Assert.Equal("/settings/apps?add=true&app=Split&done=uninstall&of=screen-split", uninstalled.Headers.Location?.PathAndQuery);
        Assert.Contains("Les scènes apparaissent dès qu’un widget", hiddenWhenUninstalled, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_scene_split_in_two_shown_on_a_screen_reaches_the_player_with_its_parts_at_Publier()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (welcome, welcomeImages) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "a.png");
        var (agenda, agendaImages) = await PublishedPlaylistAsync(host, owner, horizon, "Agenda", "b.png");
        var (hall, token) = await PairAsync(host, owner, "Hall", zone, welcome);
        await PublishScreensAsync(owner);
        await SplitAsync(owner, true);

        var created = await CreateSceneAsync(owner, "Accueil Siège", "TwoThirdsThird", parts: [welcome, agenda]);
        var scene = await SceneAsync(host, horizon, "Accueil Siège");
        var list = await PageAsync(owner, "/scenes");
        var window = await PageAsync(owner, $"/screens?open={hall}");
        var shown = await ShowSceneAsync(host, owner, horizon, hall, "Hall", zone, scene);
        var before = await StateAsync(Device(host, token));
        await PublishScreensAsync(owner);
        var after = await StateAsync(Device(host, token));
        var card = await PageAsync(owner, "/screens");

        Assert.Equal("/scenes?done=Created", created.Headers.Location?.PathAndQuery);
        Assert.Contains("2/3 + 1/3 · 2 parties", list, StringComparison.Ordinal);
        Assert.Contains($"value=\"scene:{scene}\"", window, StringComparison.Ordinal);
        Assert.Equal("/screens?done=SavedPending", shown.Headers.Location?.PathAndQuery);
        Assert.Null(before.Parts);
        Assert.Equal("columns", after.Split);
        Assert.Equal([2, 1], after.Parts!.Select(p => p.Weight));
        Assert.Equal(after.Parts![0].Images.Select(i => i.Url), after.Images.Select(i => i.Url));
        Assert.Contains(welcomeImages[0].ToString(), after.Parts[0].Images[0].Url, StringComparison.Ordinal);
        Assert.Contains(agendaImages[0].ToString(), after.Parts[1].Images[0].Url, StringComparison.Ordinal);
        Assert.Contains("Accueil Siège", card, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_widgets_of_a_scene_replace_those_of_the_screen_while_it_shows_the_scene()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (welcome, _) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "a.png");
        var (hall, token) = await PairAsync(host, owner, "Hall", zone, welcome);
        await WidgetSwitchAsync(owner, "Clock", true);
        await WidgetSwitchAsync(owner, "Message", true);
        await SaveAsync(owner, hall, await ScreenVersionAsync(host, horizon, hall), "Hall", zone, welcome,
            ("Input.W.Shown", "Clock"), ("Input.W.Clock.On", "true"), ("Input.W.Clock.Place", "BottomRight"));
        await PublishScreensAsync(owner);
        var screenOnly = await StateAsync(Device(host, token));

        await CreateSceneAsync(owner, "Salle de pause", "Full", "Landscape", [welcome],
            ("Input.W.Shown", "Message"), ("Input.W.Message.On", "true"), ("Input.W.Message.Place", "TopLeft"), ("Input.W.Message.Text", "Bonjour"));
        var scene = await SceneAsync(host, horizon, "Salle de pause");
        await ShowSceneAsync(host, owner, horizon, hall, "Hall", zone, scene);
        await PublishScreensAsync(owner);
        var withScene = await StateAsync(Device(host, token));
        var window = await PageAsync(owner, $"/screens?open={hall}&tab=widgets");

        Assert.Equal("clock", Assert.Single(screenOnly.Widgets!).Kind);
        Assert.Equal("message", Assert.Single(withScene.Widgets!).Kind);
        Assert.Null(withScene.Parts);
        Assert.Contains("Cet écran diffuse la scène « Salle de pause »", window, StringComparison.Ordinal);
    }

    [Fact]
    public async Task What_a_scene_needs_is_refused_while_it_is_used()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (welcome, _) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "a.png");
        var (hall, _) = await PairAsync(host, owner, "Hall", zone, welcome);
        await SplitAsync(owner, true);
        await CreateSceneAsync(owner, "Accueil Siège", "Halves", parts: [welcome, null]);
        var scene = await SceneAsync(host, horizon, "Accueil Siège");
        await ShowSceneAsync(host, owner, horizon, hall, "Hall", zone, scene);

        var portrait = await TextAsync(await ShowSceneAsync(host, owner, horizon, hall, "Hall", zone, scene, ("Input.Orientation", "Portrait")));
        var format = await TextAsync(await SaveSceneAsync(host, owner, horizon, scene, "Accueil Siège", "Halves", "Portrait", [welcome, null]));
        var delete = await TextAsync(await DeleteSceneAsync(owner, scene));
        var split = await SplitAsync(owner, false);
        var splitOff = await SplitSwitchAsync(owner, false);
        var name = await TextAsync(await SaveSceneAsync(host, owner, horizon, scene, " ", "Halves", "Landscape", [welcome, null]));
        await SaveAsync(owner, hall, await ScreenVersionAsync(host, horizon, hall), "Hall", zone, welcome);
        var deleted = await DeleteSceneAsync(owner, scene);

        Assert.Contains("La scène et l’écran n’ont pas le même format.", portrait, StringComparison.Ordinal);
        Assert.Contains("Le format ne change pas tant que la scène est diffusée ou programmée : Hall.", format, StringComparison.Ordinal);
        Assert.Contains("« Accueil Siège » est diffusée ou programmée : Hall.", delete, StringComparison.Ordinal);
        Assert.StartsWith("/settings/apps?refused=screen-split&names=Accueil", split.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
        Assert.StartsWith("/settings/apps?refused=screen-split&names=Accueil", splitOff.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
        Assert.Contains("Donnez un nom à la scène.", name, StringComparison.Ordinal);
        Assert.Equal("/scenes?done=Deleted", deleted.Headers.Location?.PathAndQuery);
        Assert.Equal(0, await InScreensAsync(host, horizon, db => db.Scenes.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task The_last_widget_stays_on_while_a_scene_carries_widgets_and_the_screen_is_not_split()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        await WidgetSwitchAsync(owner, "Clock", true);
        await CreateSceneAsync(owner, "Salle de pause", "Full", more: [("Input.W.Shown", "Clock"), ("Input.W.Clock.On", "true"), ("Input.W.Clock.Place", "TopLeft")]);

        var refused = await WidgetSwitchAsync(owner, "Clock", false);
        var page = await PageAsync(owner, refused.Headers.Location!.PathAndQuery);
        await SplitAsync(owner, true);
        var allowed = await WidgetSwitchAsync(owner, "Clock", false);

        Assert.StartsWith("/settings/widgets?refused=Clock&scenes=Salle", refused.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
        Assert.Contains("est le dernier widget activé, et ces scènes portent des widgets : Salle de pause.", page, StringComparison.Ordinal);
        Assert.Equal("/settings/widgets?done=off&kind=Clock", allowed.Headers.Location?.PathAndQuery);
    }

    [Fact]
    public async Task A_programmed_scene_reaches_the_player_as_a_slot_with_its_parts_and_only_screens_of_its_format()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var zone = (await ZonesAsync(host, horizon))[0];
        var owner = await host.SignedInClientAsync(Owner);
        var (welcome, _) = await PublishedPlaylistAsync(host, owner, horizon, "Bienvenue", "a.png");
        var (agenda, _) = await PublishedPlaylistAsync(host, owner, horizon, "Agenda", "b.png");
        var (hall, token) = await PairAsync(host, owner, "Hall", zone, welcome);
        await SplitAsync(owner, true);
        await CreateSceneAsync(owner, "Hall portrait", "Thirds", "Portrait", [welcome, agenda, welcome]);
        await CreateSceneAsync(owner, "Accueil Siège", "Halves", parts: [welcome, agenda]);
        var portrait = await SceneAsync(host, horizon, "Hall portrait");
        var landscape = await SceneAsync(host, horizon, "Accueil Siège");

        var wrong = await TextAsync(await ProgramAsync(owner, $"scene:{portrait}", hall));
        var right = await ProgramAsync(owner, $"scene:{landscape}", hall);
        await PublishScreensAsync(owner);
        var state = await StateAsync(Device(host, token));
        var schedules = await PageAsync(owner, "/schedules");
        var refusedDelete = await TextAsync(await DeleteSceneAsync(owner, landscape));

        Assert.Contains("Un écran visé n’a pas le format de la scène.", wrong, StringComparison.Ordinal);
        Assert.StartsWith("/schedules", right.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
        var slot = Assert.Single(state.Slots!);
        Assert.Equal([1, 1], slot.Parts!.Select(p => p.Weight));
        Assert.Equal("columns", slot.Split);
        Assert.Contains("Accueil Siège", schedules, StringComparison.Ordinal);
        Assert.Contains("1 programmation", refusedDelete, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Another_company_never_sees_a_scene()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var atlas = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Paul, "Atlas"));
        var owner = await host.SignedInClientAsync(Owner);
        var paul = await host.SignedInClientAsync(Paul);
        await SplitAsync(owner, true);
        await SplitAsync(paul, true);
        await CreateSceneAsync(owner, "Accueil Siège", "Halves");
        var scene = await SceneAsync(host, horizon, "Accueil Siège");

        var list = await PageAsync(paul, "/scenes");
        var open = await PageAsync(paul, $"/scenes?open={scene}");
        var delete = await DeleteSceneAsync(paul, scene);

        Assert.DoesNotContain("Accueil Siège", list, StringComparison.Ordinal);
        Assert.Contains("Cette scène n’existe plus.", open, StringComparison.Ordinal);
        Assert.Equal(0, await InScreensAsync(host, atlas, db => db.Scenes.CountAsync(TestContext.Current.CancellationToken)));
        Assert.Equal(1, await InScreensAsync(host, horizon, db => db.Scenes.CountAsync(TestContext.Current.CancellationToken)));
        Assert.NotEqual(System.Net.HttpStatusCode.Redirect, delete.StatusCode);
    }

    private static Task<HttpResponseMessage> ProgramAsync(HttpClient client, string playlist, Guid screen) =>
        PostAsync(client, "/schedules?new=true", "schedule",
            ("playlist", playlist), ("target", "screens"), ("screen", screen.ToString()), ("period-mode", "none"), ("hours-mode", "all"));
}
