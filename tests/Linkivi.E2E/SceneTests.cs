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
        await Assertions.Expect(page.Locator(".side-nav").GetByRole(AriaRole.Link, new() { Name = "Scènes" })).ToHaveCountAsync(0);

        await page.GotoAsync("/settings/apps");
        await Assertions.Expect(page.GetByText("Découpage d’écran")).ToHaveCountAsync(0);
        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter une application" }).ClickAsync();
        await page.Locator(".store-name", new() { HasText = "Découpage d’écran" }).ClickAsync();
        await page.Locator(".store-sheet").GetByRole(AriaRole.Button, new() { Name = "Installer" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("« Découpage d’écran » est installée.");
        await Assertions.Expect(page.Locator(".store-sheet")).ToContainTextAsync("Installée");
        await Assertions.Expect(page.Locator(".store-sheet").GetByRole(AriaRole.Button, new() { Name = "Désinstaller" })).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "store-decoupage-installee");
        await page.GotoAsync("/settings/apps");
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Désinstaller" })).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Switch, new() { NameRegex = new Regex("^Découpage d’écran") })).ToHaveAttributeAsync("aria-checked", "true");
        await RunningLinkivi.CaptureAsync(page, "applications-decoupage-installee");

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
        await dialog.GetByLabel("Nom").FillAsync("Accueil 1");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("est connecté");
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();
        await dialog.GetByRole(AriaRole.Combobox, new() { Name = "Liste ou scène" }).And(dialog.Locator(".select-button")).ClickAsync();
        await dialog.GetByRole(AriaRole.Tab, new() { Name = "Scènes" }).ClickAsync();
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
}
