using Microsoft.Playwright;

namespace Linkivi.E2E;

[Trait("Category", "E2E")]
public class HomePageTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task A_visitor_switches_the_interface_from_english_to_french_and_back()
    {
        var page = await linkivi.NewPageAsync("en-US");

        await page.GotoAsync("/");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Welcome to Linkivi");

        await page.GetByRole(AriaRole.Link, new() { Name = "Français" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Bienvenue dans Linkivi");
        await Assertions.Expect(page.Locator("html")).ToHaveAttributeAsync("lang", "fr");
        await page.ScreenshotAsync(new() { Path = Path.Combine(RunningLinkivi.CapturesFolder, "accueil-fr.png"), FullPage = true });

        await page.ReloadAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Bienvenue dans Linkivi");

        await page.GetByRole(AriaRole.Link, new() { Name = "English" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Welcome to Linkivi");
        await page.ScreenshotAsync(new() { Path = Path.Combine(RunningLinkivi.CapturesFolder, "accueil-en.png"), FullPage = true });
    }

    [Fact]
    public async Task A_french_browser_opens_linkivi_in_french()
    {
        var page = await linkivi.NewPageAsync("fr-CH");

        await page.GotoAsync("/");

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Bienvenue dans Linkivi");
    }
}
