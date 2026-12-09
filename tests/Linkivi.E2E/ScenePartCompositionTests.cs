using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>A composition at the format of a part of a scene, then a copy at that format of one of another shape (compositions.md, rules 2 bis to 2 quater).</summary>
[Trait("Category", "E2E")]
public class ScenePartCompositionTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task A_part_gets_a_composition_at_its_format_and_one_of_another_shape_is_copied_at_the_right_format()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await PlaylistTests.ImportAsync(page, ("Façade.jpg", SKColors.SteelBlue));
        await ScreenTests.CreatePlaylistAsync(page, "Infos");
        var infos = new Uri(page.Url).AbsolutePath.Split('/')[^1];

        await page.GotoAsync("/scenes?new=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Nom").FillAsync("Accueil");
        await AccountJourneys.ChooseAsync(dialog, "Liste de la partie 1", "Infos");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer la scène" }).ClickAsync();
        await page.Locator(".scene-card", new() { HasText = "Accueil" }).ClickAsync();
        await dialog.Locator("[data-scene-compose='2']").ClickAsync();

        var start = page.GetByRole(AriaRole.Dialog, new() { Name = "Nouvelle composition" });
        await Assertions.Expect(start.Locator(".ce-choice[data-format='col2']")).ToHaveClassAsync(new Regex(@"\bon\b"));
        await RunningLinkivi.CaptureAsync(page, "composition-format-partie");
        await start.Locator(".ce-choice", new() { HasText = "Paysage" }).ClickAsync();
        await RunningLinkivi.CaptureAsync(page, "composition-format-paysage");
        await start.Locator(".ce-choice", new() { HasText = "Plus haut que large" }).ClickAsync();
        await RunningLinkivi.CaptureAsync(page, "composition-format-portrait");
        await start.Locator(".ce-choice[data-format='col2']").ClickAsync();
        await start.Locator(".ce-bigrid").GetByRole(AriaRole.Button, new() { Name = "Bienvenue", Exact = true }).ClickAsync();
        var composer = page.Locator(".ce");
        await Assertions.Expect(composer.Locator(".ce-saved")).ToHaveTextAsync("Enregistré", new() { Timeout = 10_000 });
        await Assertions.Expect(composer.Locator(".ce-top a").First).ToHaveTextAsync("Accueil");
        await composer.Locator(".ce-top a").First.ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex(@"/scenes\?open="));
        await Assertions.Expect(page.GetByRole(AriaRole.Dialog).Locator(".scene-part[data-part='2']")).ToContainTextAsync("Accueil · partie 2");
        await Assertions.Expect(page.GetByRole(AriaRole.Dialog).Locator(".scene-odd")).ToHaveCountAsync(0);

        await page.GotoAsync($"/compositions/new?playlist={infos}");
        await start.Locator(".ce-choice", new() { HasText = "Paysage" }).ClickAsync();
        await start.Locator(".ce-bigrid").GetByRole(AriaRole.Button, new() { Name = "Bienvenue", Exact = true }).ClickAsync();
        await Assertions.Expect(composer.Locator(".ce-saved")).ToHaveTextAsync("Enregistré", new() { Timeout = 10_000 });
        await page.GotoAsync("/scenes");
        await page.Locator(".scene-card", new() { HasText = "Accueil" }).ClickAsync();
        await Assertions.Expect(dialog.Locator(".scene-part[data-part='1'] .scene-odd")).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "scene-forme-differente");
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Créer une copie au format de la partie" }).ClickAsync();
        await Assertions.Expect(composer.Locator(".ce-saved")).ToHaveTextAsync("Enregistré", new() { Timeout = 10_000 });
        await composer.Locator(".ce-top a").First.ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Dialog).Locator(".scene-odd")).ToHaveCountAsync(0);

        await dialog.GetByRole(AriaRole.Combobox, new() { Name = "Liste de la partie 2" }).And(dialog.Locator(".select-button")).ClickAsync();
        await dialog.GetByRole(AriaRole.Tab, new() { Name = "Compositions" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Option).Filter(new() { Visible = true }).First.ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await page.Locator(".scene-card", new() { HasText = "Accueil" }).ClickAsync();
        await Assertions.Expect(dialog.Locator(".scene-part[data-part='2'] .scene-compose")).ToHaveAttributeAsync("href", new Regex("fixed=true"));
        await RunningLinkivi.CaptureAsync(page, "scene-partie-fixe-composition");
    }
}
