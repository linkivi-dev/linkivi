using Microsoft.Playwright;

namespace Linkivi.E2E;

[Trait("Category", "E2E")]
public class LanguageTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task A_visitor_switches_the_sign_in_page_from_english_to_french_and_back()
    {
        var page = await linkivi.NewPageAsync("en-US");
        await page.GotoAsync("/login");
        var heading = page.GetByRole(AriaRole.Heading, new() { Level = 1 });
        await Assertions.Expect(heading).ToHaveTextAsync("Sign in");

        await AccountJourneys.ChooseAsync(page.Locator("body"), "Language", "Français");
        await Assertions.Expect(heading).ToHaveTextAsync("Se connecter");
        await Assertions.Expect(page.Locator("html")).ToHaveAttributeAsync("lang", "fr");
        await RunningLinkivi.CaptureAsync(page, "connexion-fr");

        await page.ReloadAsync();
        await Assertions.Expect(heading).ToHaveTextAsync("Se connecter");

        await AccountJourneys.ChooseAsync(page.Locator("body"), "Langue", "English");
        await Assertions.Expect(heading).ToHaveTextAsync("Sign in");
        await RunningLinkivi.CaptureAsync(page, "connexion-en");
    }

    [Fact]
    public async Task A_french_browser_opens_linkivi_in_french()
    {
        var page = await linkivi.NewPageAsync("fr-CH");

        await page.GotoAsync("/login");

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Se connecter");
    }
}
