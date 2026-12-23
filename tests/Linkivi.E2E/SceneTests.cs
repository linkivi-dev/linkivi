using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>Scènes (scenes.md, parcours P1): a split scene built in its window, chosen on a screen and played in parts by the web player.</summary>
[Trait("Category", "E2E")]
public class SceneTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task A_split_scene_chosen_on_a_screen_is_played_in_two_parts_at_Publier()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await PlaylistTests.ImportAsync(page, ("Façade.jpg", SKColors.SteelBlue));
        await ScreenTests.CreatePlaylistAsync(page, "Bienvenue");
        await ScreenTests.CreatePlaylistAsync(page, "Infos");
        await page.Locator(".side-nav").GetByRole(AriaRole.Link, new() { Name = "Scènes" }).ClickAsync();
        await Assertions.Expect(page.GetByText("Aucune scène")).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "scenes-vide");
        await page.GotoAsync("/scenes?new=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Nom").FillAsync("Accueil partagé");
        await dialog.Locator("label.scene-layout", new() { HasText = "2/3 + 1/3" }).ClickAsync();
        await Assertions.Expect(dialog.Locator(".scene-edit-parts .scene-part[data-part='2']")).ToBeVisibleAsync();
        await Assertions.Expect(dialog.Locator(".scene-edit-parts .scene-part[data-part='3']")).ToBeHiddenAsync();
        await Assertions.Expect(dialog.Locator(".scene-part[data-part='1'] .screen-slide")).ToHaveCountAsync(0);
        await dialog.GetByRole(AriaRole.Combobox, new() { Name = "Liste de la partie 2" }).And(dialog.Locator(".select-button")).ClickAsync();
        var list = dialog.Locator(".scene-part[data-part='2'] .select-list");
        await Assertions.Expect(list).ToBeVisibleAsync();
        var stage = await dialog.Locator(".preview-stage").BoundingBoxAsync();
        var shown = await list.BoundingBoxAsync();
        Assert.True(shown!.Y >= stage!.Y && shown.Y + shown.Height <= stage.Y + stage.Height + 1, "La liste déroulante d'une partie reste dans l'aperçu.");
        Assert.True(shown.Width >= 299 && shown.X >= stage.X - 1 && shown.X + shown.Width <= stage.X + stage.Width + 1, "Elle est assez large pour l'aperçu et le nom, sans sortir de l'aperçu.");
        await Assertions.Expect(list.GetByRole(AriaRole.Option, new() { Name = "Bienvenue" }).Locator(".select-thumb img")).ToHaveJSPropertyAsync("complete", true);
        await Assertions.Expect(list.GetByRole(AriaRole.Option, new() { Name = "Bienvenue" })).ToContainTextAsync("1 contenu");
        await Assertions.Expect(list.GetByRole(AriaRole.Option, new() { Name = "Bienvenue" })).ToHaveAttributeAsync("title", "Bienvenue");
        await RunningLinkivi.CaptureAsync(page, "scene-liste-ouverte");
        await page.Keyboard.PressAsync("Escape");
        await AccountJourneys.ChooseAsync(dialog, "Liste de la partie 1", "Bienvenue");
        await Assertions.Expect(dialog.Locator(".scene-part[data-part='1'] .screen-slide.is-on")).ToHaveCountAsync(1);
        await AccountJourneys.ChooseAsync(dialog, "Liste de la partie 2", "Infos");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await RunningLinkivi.CaptureAsync(page, "scene-fenetre");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer la scène" }).ClickAsync();
        await Assertions.Expect(page.Locator(".scene-card, .card", new() { HasText = "Accueil partagé" }).First).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "scenes-liste");

        var player = await linkivi.NewPageAsync("fr-CH");
        await player.SetViewportSizeAsync(1280, 720);
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await page.GotoAsync("/screens?connect=true");
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync("Accueil 1");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("est connecté");
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();
        await dialog.GetByRole(AriaRole.Combobox, new() { Name = "Liste ou scène" }).And(dialog.Locator(".select-button")).ClickAsync();
        await dialog.GetByRole(AriaRole.Tab, new() { Name = "Scènes" }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Option, new() { Name = "Accueil partagé" }).Locator(".select-thumb-scene i")).ToHaveCountAsync(2);
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await RunningLinkivi.CaptureAsync(page, "ecran-choix-scene");
        await dialog.GetByRole(AriaRole.Option, new() { Name = "Accueil partagé" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");
        await RunningLinkivi.CaptureAsync(page, "ecrans-scene");

        await Assertions.Expect(player.Locator(".parts.visible > .part")).ToHaveCountAsync(2);
        await Assertions.Expect(player.Locator(".parts .part").First.Locator(".layer.visible")).ToHaveCountAsync(1);
        await Assertions.Expect(player.Locator(".parts .part .layer.visible").First).ToHaveJSPropertyAsync("naturalWidth", 1920);
        await player.WaitForTimeoutAsync(1500);
        await RunningLinkivi.CaptureAsync(player, "player-scene");
    }

    [Fact]
    public async Task A_scene_with_a_fixed_part_is_duplicated_and_plays_in_the_middle_of_a_playlist()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await PlaylistTests.ImportAsync(page, ("Façade.jpg", SKColors.SteelBlue), ("Logo.jpg", SKColors.Orange));
        await ScreenTests.CreatePlaylistAsync(page, "Infos");
        await ScreenTests.CreatePlaylistAsync(page, "Bienvenue");
        var welcome = new Uri(page.Url).AbsolutePath;

        await page.GotoAsync("/scenes?new=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Nom").FillAsync("Partagé");
        await AccountJourneys.ChooseAsync(dialog, "Liste de la partie 1", "Infos");
        await dialog.GetByRole(AriaRole.Combobox, new() { Name = "Liste de la partie 2" }).And(dialog.Locator(".select-button")).ClickAsync();
        await dialog.GetByRole(AriaRole.Tab, new() { Name = "Médias" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Option, new() { Name = "Logo" }).ClickAsync();
        await Assertions.Expect(dialog.Locator(".scene-part[data-part='2'] .screen-slide")).ToHaveCountAsync(1);
        await RunningLinkivi.CaptureAsync(page, "scene-partie-fixe");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer la scène" }).ClickAsync();
        await page.Locator(".scene-card", new() { HasText = "Partagé" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Dupliquer" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Scène dupliquée.");
        await Assertions.Expect(dialog.GetByLabel("Nom")).ToHaveValueAsync("Partagé (copie)");

        await page.GotoAsync(welcome);
        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter : Scène" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Dialog).Locator(".tile")).ToHaveCountAsync(2);
        await RunningLinkivi.CaptureAsync(page, "liste-choix-scene");
        await page.GotoAsync(welcome + "?add=scene&at=1");
        await page.GetByRole(AriaRole.Dialog).Locator(".tile", new() { HasText = "Partagé (copie)" }).ClickAsync();
        await page.Locator("[data-picker-add]").ClickAsync();
        await Assertions.Expect(page.Locator(".content-row")).ToHaveCountAsync(2);
        await Assertions.Expect(page.Locator(".content-row").First).ToContainTextAsync("Partagé (copie)");
        await RunningLinkivi.CaptureAsync(page, "liste-avec-scene");

        var player = await linkivi.NewPageAsync("fr-CH");
        await player.SetViewportSizeAsync(1280, 720);
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await page.GotoAsync("/screens?connect=true");
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync("Accueil 1");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("est connecté");
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();
        await AccountJourneys.ChooseAsync(dialog, "Liste ou scène", "Bienvenue");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");

        await Assertions.Expect(player.Locator(".parts.visible > .part")).ToHaveCountAsync(2);
        await Assertions.Expect(player.Locator(".parts .part").Nth(1).Locator(".layer.visible")).ToHaveCountAsync(1);
        await player.WaitForTimeoutAsync(1500);
        await RunningLinkivi.CaptureAsync(player, "player-scene-dans-liste");

        await page.GotoAsync(welcome);
        await page.Locator(".app-item", new() { HasText = "Scène" }).DragToAsync(page.Locator(".page-with-panel > .page-full"), new() { TargetPosition = new() { X = 300, Y = 820 } });
        await Assertions.Expect(page).ToHaveURLAsync(new Regex(@"\?add=scene$"));
    }
}
