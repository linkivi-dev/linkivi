using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Linkivi.E2E;

[Trait("Category", "E2E")]
public class AppearanceTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task A_person_chooses_the_dark_theme_and_finds_it_again_on_another_browser()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        var email = AccountJourneys.NewEmail();
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, email);
        var html = page.Locator("html");
        await Assertions.Expect(html).ToHaveAttributeAsync("data-theme", "system");

        await page.Locator(".account-button").ClickAsync();
        await page.Locator(".submenu > summary", new() { HasText = "Apparence" }).ClickAsync();
        await RunningLinkivi.CaptureAsync(page, "menu-compte");
        await page.Locator(".submenu > summary", new() { HasText = "Langue" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Sombre" })).ToBeHiddenAsync();
        await page.Locator(".submenu > summary", new() { HasText = "Apparence" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Sombre" }).ClickAsync();
        await Assertions.Expect(html).ToHaveAttributeAsync("data-theme", "dark");
        await Assertions.Expect(page.Locator("body")).ToHaveCSSAsync("background-color", "rgb(8, 22, 40)");
        await page.GotoAsync("/organization/settings");
        await page.GetByRole(AriaRole.Combobox, new() { Name = "Fuseau horaire" }).And(page.Locator(".select-button")).ClickAsync();
        await RunningLinkivi.CaptureAsync(page, "theme-sombre");

        var otherBrowser = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignInAsync(otherBrowser, email, AccountJourneys.Password);
        await Assertions.Expect(otherBrowser.Locator("html")).ToHaveAttributeAsync("data-theme", "dark");

        await otherBrowser.Locator(".account-button").ClickAsync();
        await otherBrowser.Locator(".submenu > summary", new() { HasText = "Apparence" }).ClickAsync();
        await otherBrowser.GetByRole(AriaRole.Button, new() { Name = "Clair" }).ClickAsync();
        await Assertions.Expect(otherBrowser.Locator("html")).ToHaveAttributeAsync("data-theme", "light");

        await otherBrowser.Locator(".account-button").ClickAsync();
        await otherBrowser.Locator(".submenu > summary", new() { HasText = "Langue" }).ClickAsync();
        await otherBrowser.GetByRole(AriaRole.Button, new() { Name = "English" }).ClickAsync();
        await Assertions.Expect(otherBrowser.Locator("html")).ToHaveAttributeAsync("lang", "en");
    }

    [Fact]
    public async Task On_a_phone_the_main_sections_are_in_a_bar_at_the_bottom_and_the_rest_in_the_menu()
    {
        var context = await linkivi.Browser.NewContextAsync(new()
        {
            Locale = "fr-CH",
            BaseURL = linkivi.BaseAddress.ToString(),
            ViewportSize = new() { Width = 390, Height = 844 },
        });
        var page = await context.NewPageAsync();
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());

        var bar = page.GetByRole(AriaRole.Navigation, new() { Name = "Raccourcis" });
        await bar.GetByRole(AriaRole.Link, new() { Name = "Écrans" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/screens$"));
        await Assertions.Expect(page.GetByRole(AriaRole.Navigation, new() { Name = "Menu principal" })).ToBeHiddenAsync();
        Assert.True(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= window.innerWidth"));
        await RunningLinkivi.CaptureAsync(page, "telephone-ecrans");

        await page.Locator(".nav-button").ClickAsync();
        var menu = page.GetByRole(AriaRole.Navigation, new() { Name = "Menu principal" });
        await Assertions.Expect(menu).ToBeVisibleAsync();
        await menu.Locator(".account-menu > summary").ClickAsync();
        await menu.Locator(".account-menu").GetByRole(AriaRole.Link, new() { Name = "Réglages" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/account$"));
        await page.GetByRole(AriaRole.Navigation, new() { Name = "Réglages" }).GetByRole(AriaRole.Link, new() { Name = "Membres" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/organization/members$"));
    }

    [Fact]
    public async Task The_numeric_field_counts_with_its_buttons_and_the_keyboard()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await page.GotoAsync("/organization/settings");
        var field = page.GetByLabel("Durée par défaut d'un contenu");
        await Assertions.Expect(field).ToHaveValueAsync("10");

        await page.GetByRole(AriaRole.Button, new() { Name = "1 seconde de plus" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "1 seconde de plus" }).ClickAsync();
        await Assertions.Expect(field).ToHaveValueAsync("12");
        await field.PressAsync("ArrowDown");
        await Assertions.Expect(field).ToHaveValueAsync("11");

        await field.FillAsync("1");
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "1 seconde de moins" })).ToBeDisabledAsync();
        await field.FillAsync("3600");
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "1 seconde de plus" })).ToBeDisabledAsync();
        await RunningLinkivi.CaptureAsync(page, "champ-numerique");
    }
}
