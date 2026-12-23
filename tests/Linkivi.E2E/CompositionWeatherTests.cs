using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>
/// The Météo element of the composer (compositions.md, rule 11 quater): offered in « Dynamique » once Météo is installed, its place found
/// with « Rechercher », its sky and temperature on the page, then on the screen.
/// </summary>
[Trait("Category", "E2E")]
public class CompositionWeatherTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task A_weather_element_shows_the_weather_of_its_place_in_the_composer_then_on_the_screen()
    {
        var player = await linkivi.NewPageAsync("fr-CH");
        await player.SetViewportSizeAsync(1280, 720);
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));

        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        var dialog = page.GetByRole(AriaRole.Dialog);
        await page.GotoAsync("/settings/apps");
        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter une application" }).ClickAsync();
        await dialog.Locator(".store-card .store-name", new() { HasText = "Météo" }).ClickAsync();
        await dialog.Locator(".store-page-head").GetByRole(AriaRole.Button, new() { Name = "Installer" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("« Météo » est installée.");

        await CompositionTests.NewPlaylistAsync(page, "Accueil");
        await page.Locator("#apps").GetByRole(AriaRole.Link, new() { Name = "Ajouter : Composition" }).ClickAsync();
        await dialog.GetByTestId("new-composition").ClickAsync();
        await page.GetByRole(AriaRole.Dialog, new() { Name = "Nouvelle composition" }).GetByRole(AriaRole.Button, new() { Name = "Page vide" }).ClickAsync();
        var composer = page.Locator(".ce");
        await composer.Locator(".ce-rail").GetByRole(AriaRole.Button, new() { Name = "Dynamique" }).ClickAsync();
        await composer.Locator("[data-add=weather]").ClickAsync();
        var element = composer.Locator(".cx-weather");
        await Assertions.Expect(element).ToHaveCountAsync(1);
        var side = composer.Locator(".ce-side");
        await side.GetByRole(AriaRole.Searchbox, new() { Name = "Lieu" }).FillAsync("Lausanne");
        await side.GetByRole(AriaRole.Button, new() { Name = "Rechercher" }).ClickAsync();
        await side.Locator(".ce-wx-pick", new() { HasText = "Lausanne" }).ClickAsync();
        await Assertions.Expect(side.Locator(".ce-wx-found")).ToContainTextAsync("Lausanne");
        await Assertions.Expect(element).ToContainTextAsync("Lausanne");
        await Assertions.Expect(element.Locator("b").First).ToHaveTextAsync(new Regex(@"^-?\d+°$"));
        await side.GetByRole(AriaRole.Button, new() { Name = "Et 3 jours" }).ClickAsync();
        await RunningLinkivi.CaptureAsync(page, "composition-meteo");
        await composer.GetByRole(AriaRole.Button, new() { Name = "Terminé" }).ClickAsync();
        await Assertions.Expect(page.Locator(".content-row")).ToContainTextAsync("Composition");

        await page.GotoAsync("/screens?connect=true");
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync("Accueil 1");
        await AccountJourneys.ChooseAsync(dialog, "Liste diffusée", "Accueil");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();

        var shown = player.Locator(".page-layer.visible .cx-weather");
        await Assertions.Expect(shown).ToContainTextAsync("Lausanne", new() { Timeout = 20_000 });
        await Assertions.Expect(shown.Locator("b").First).ToHaveTextAsync(new Regex(@"^-?\d+°$"));
        await Assertions.Expect(player.Locator(".boot-screen")).ToHaveCountAsync(0);
        await player.WaitForTimeoutAsync(1000);
        await RunningLinkivi.CaptureAsync(player, "player-composition-meteo");
    }
}
