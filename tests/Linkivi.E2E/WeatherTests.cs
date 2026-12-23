using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>
/// The Météo application (applications.md, rules 61 to 69): installed from the Store, its widget set on a screen with a place found by
/// « Rechercher », shown in a band with the sky of now and of each next day, then uninstalled.
/// </summary>
[Trait("Category", "E2E")]
public class WeatherTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task The_weather_installed_from_the_store_shows_its_skies_in_a_band_of_the_screen()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        var player = await linkivi.NewPageAsync("fr-CH");
        await player.SetViewportSizeAsync(1280, 720);
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await page.GotoAsync("/screens?connect=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync("Accueil 1");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();

        await page.GotoAsync("/settings/widgets");
        await Assertions.Expect(page.Locator(".page-full")).Not.ToContainTextAsync("Météo");
        await page.GotoAsync("/settings/apps");
        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter une application" }).ClickAsync();
        await dialog.Locator(".store-card .store-name", new() { HasText = "Météo" }).ClickAsync();
        await dialog.Locator(".store-page-head").GetByRole(AriaRole.Button, new() { Name = "Installer" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("« Météo » est installée.");

        await page.GotoAsync("/settings/widgets");
        await page.GetByRole(AriaRole.Switch, new() { Name = "« Météo » pour l’entreprise" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("« Météo » est activé.");
        await page.GotoAsync("/screens");
        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();
        await dialog.Locator("label[for=screen-tab-widgets]").ClickAsync();
        var weather = dialog.Locator(".wg-item[data-kind=Weather]");
        await weather.Locator("label.switch").ClickAsync();
        await weather.GetByLabel("Lieu").FillAsync("Saint-Martin");
        await weather.GetByLabel("Lieu").PressAsync("Enter");
        await Assertions.Expect(weather.Locator(".wx-results")).ToContainTextAsync("Fribourg, Suisse");
        await weather.GetByLabel("Lieu").FillAsync("Lausanne");
        await weather.GetByRole(AriaRole.Button, new() { Name = "Rechercher" }).ClickAsync();
        await weather.Locator(".wx-results button", new() { HasText = "Lausanne" }).ClickAsync();
        await Assertions.Expect(weather.Locator(".wx-found")).ToContainTextAsync("Vaud, Suisse");
        await Assertions.Expect(weather.GetByLabel("Nom sur l’écran")).ToHaveValueAsync("Lausanne");
        await weather.GetByText("Et 3 jours").ClickAsync();
        await weather.Locator("label:has(input[name$='Weather.Wind'][value=true])").ClickAsync();
        await dialog.Locator("[data-slots=Weather] .wd-slot[data-place=BandBottom]").ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();
        await dialog.Locator("label[for=screen-tab-widgets]").ClickAsync();
        var band = dialog.Locator(".wd-layer > [data-wd=weather]");
        await Assertions.Expect(band).ToHaveClassAsync(new Regex("wd-band-bottom"));
        await Assertions.Expect(band.Locator(".wd-day .wd-sky")).ToHaveCountAsync(3);
        await Assertions.Expect(band.Locator(".wd-where")).ToHaveTextAsync("Lausanne");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await RunningLinkivi.CaptureAsync(page, "widget-meteo");
        await page.GotoAsync("/screens");
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");

        var shown = player.Locator(".widgets [data-wd=weather]");
        await Assertions.Expect(shown.Locator(".wd-day .wd-sky")).ToHaveCountAsync(3, new() { Timeout = 15_000 });
        await Assertions.Expect(shown.Locator(".wd-temp")).ToHaveTextAsync(new Regex(@"^-?\d+°$"));
        await Assertions.Expect(player.Locator(".boot-screen")).ToHaveCountAsync(0, new() { Timeout = 15_000 });
        await RunningLinkivi.CaptureAsync(player, "widget-meteo-player");
        await Assertions.Expect(shown.Locator(".wd-wind")).ToBeVisibleAsync();
        await ExpectToFitAsync(shown);
        await player.SetViewportSizeAsync(720, 1280);
        await ExpectToFitAsync(shown);
        await RunningLinkivi.CaptureAsync(player, "widget-meteo-player-portrait");

        await page.GotoAsync("/settings/apps?uninstall=weather");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Désinstaller" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("« Météo » est désinstallée.");
        await page.GotoAsync("/settings/widgets");
        await Assertions.Expect(page.Locator(".page-full")).Not.ToContainTextAsync("Météo");
    }

    /// <summary>Nothing of the widget is cut (applications.md, rules 24 and 67).</summary>
    private static async Task ExpectToFitAsync(ILocator widget) =>
        Assert.True(await widget.EvaluateAsync<bool>("""
            (box) => {
              const outer = box.getBoundingClientRect();
              return [...box.querySelectorAll("span, b, small, svg")].every((part) => {
                const inner = part.getBoundingClientRect();
                return inner.width === 0 || (inner.left >= outer.left - 1 && inner.right <= outer.right + 1 && inner.top >= outer.top - 1 && inner.bottom <= outer.bottom + 1);
              });
            }
            """));

    [Fact]
    public async Task A_weather_content_is_previewed_added_to_a_list_and_played_full_page_by_the_screen()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        var dialog = page.GetByRole(AriaRole.Dialog);
        await page.GotoAsync("/settings/apps");
        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter une application" }).ClickAsync();
        await dialog.Locator(".store-card .store-name", new() { HasText = "Météo" }).ClickAsync();
        await dialog.Locator(".store-page-head").GetByRole(AriaRole.Button, new() { Name = "Installer" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("« Météo » est installée.");
        await page.GotoAsync("/playlists?new=true");
        await dialog.GetByLabel("Nom").FillAsync("Accueil");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter : Météo" }).ClickAsync();
        await Assertions.Expect(dialog).ToContainTextAsync("Choisissez un lieu pour voir sa météo ici.");
        await dialog.GetByLabel("Lieu").FillAsync("Lausanne");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Rechercher" }).ClickAsync();
        await dialog.Locator(".wx-results button", new() { HasText = "Lausanne" }).ClickAsync();
        await Assertions.Expect(dialog.Locator(".wx-found")).ToContainTextAsync("Vaud, Suisse");
        await Assertions.Expect(dialog.GetByLabel("Nom dans la liste")).ToHaveValueAsync("Météo · Lausanne");
        var preview = dialog.Locator("[data-weather-preview]");
        await Assertions.Expect(preview.Locator(".wxp-place")).ToHaveTextAsync("Lausanne");
        await Assertions.Expect(preview.Locator(".wxp-day")).ToHaveCountAsync(4);
        await Assertions.Expect(preview.Locator(".wxp-temp b")).ToHaveTextAsync(new Regex(@"^-?\d+°$"));
        await Assertions.Expect(dialog.Locator("[data-weather-note]")).ToContainTextAsync("Données réelles de Lausanne");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await SettingsColumn.ChoicesFillAsync(page);
        await RunningLinkivi.CaptureAsync(page, "meteo-fenetre");
        await dialog.Locator(".weather-looks label", new() { HasText = "Grand, le temps qu’il fait" }).ClickAsync();
        await Assertions.Expect(preview.Locator(".wxp.is-today")).ToBeVisibleAsync();
        await Assertions.Expect(preview.Locator(".wxp-day")).ToHaveCountAsync(0);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Ajouter à la liste" }).ClickAsync();

        var row = page.Locator(".content-row");
        await Assertions.Expect(row).ToContainTextAsync("Météo · Lausanne");
        await Assertions.Expect(row).ToContainTextAsync("Aujourd’hui");
        await RunningLinkivi.CaptureAsync(page, "meteo-liste");

        var player = await linkivi.NewPageAsync("fr-CH");
        await player.SetViewportSizeAsync(1280, 720);
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await page.GotoAsync("/screens?connect=true");
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync("Accueil 1");
        await AccountJourneys.ChooseAsync(dialog, "Liste diffusée", "Accueil");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();

        await Assertions.Expect(player.Locator(".wxp .wxp-place")).ToHaveTextAsync("Lausanne", new() { Timeout = 15_000 });
        await Assertions.Expect(player.Locator(".wxp .wxp-temp b")).ToHaveTextAsync(new Regex(@"^-?\d+°$"));
        await Assertions.Expect(player.Locator(".boot-screen")).ToHaveCountAsync(0, new() { Timeout = 15_000 });
        await RunningLinkivi.CaptureAsync(player, "meteo-player");
    }
}
