using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>The screens follow the organization's language, not the device's (players.md, rule 13; organisations.md, rule 4 ter).</summary>
[Trait("Category", "E2E")]
public class ScreenLanguageTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task A_player_in_a_french_browser_shows_the_english_chosen_in_the_settings_once_connected()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await page.GotoAsync("/organization/settings");
        var settings = page.Locator("form.section").First;
        await AccountJourneys.ChooseAsync(settings, "Langue des écrans", "English");
        await RunningLinkivi.CaptureAsync(page, "reglages-langue-des-ecrans");
        await settings.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await page.ReloadAsync();
        await Assertions.Expect(page.Locator("#org-language")).ToHaveValueAsync("en");

        var player = await linkivi.NewPageAsync("fr-CH");
        await player.SetViewportSizeAsync(1280, 720);
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await Assertions.Expect(player.Locator("html")).ToHaveAttributeAsync("lang", "fr");
        await page.GotoAsync("/screens");
        await page.GetByRole(AriaRole.Link, new() { Name = "Connecter un écran" }).First.ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync("Accueil 1");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();

        await Assertions.Expect(player.Locator(".neutral-screen.visible")).ToContainTextAsync("Accueil 1");
        await Assertions.Expect(player.Locator("html")).ToHaveAttributeAsync("lang", "en");
        await Assertions.Expect(player.Locator(".offline-badge")).ToHaveTextAsync("Offline");
        await Assertions.Expect(player.Locator(".status-note")).ToBeHiddenAsync();
        await player.ReloadAsync();
        await Assertions.Expect(player.Locator(".neutral-screen.visible")).ToContainTextAsync("Accueil 1");
        await Assertions.Expect(player.Locator("html")).ToHaveAttributeAsync("lang", "en");
    }
}
