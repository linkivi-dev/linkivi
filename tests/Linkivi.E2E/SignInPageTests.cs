using Microsoft.Playwright;

namespace Linkivi.E2E;

[Trait("Category", "E2E")]
public class SignInPageTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task The_sign_in_pages_show_sample_screens_on_a_computer_and_only_the_form_on_a_phone()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await page.GotoAsync("/login");

        await Assertions.Expect(page.Locator(".auth-hero")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".auth-hero")).ToContainTextAsync("Informez tout le monde,");
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Ouvrir le player web" })).ToHaveAttributeAsync("href", "/player");
        await RunningLinkivi.CaptureAsync(page, "connexion-ordinateur");

        await page.GetByRole(AriaRole.Link, new() { Name = "Créer un espace" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Créer votre espace");
        await Assertions.Expect(page.Locator(".auth-hero")).ToBeVisibleAsync();

        await page.SetViewportSizeAsync(390, 844);
        await page.GotoAsync("/forgot-password");
        await Assertions.Expect(page.Locator(".auth-hero")).ToBeHiddenAsync();
        await Assertions.Expect(page.GetByLabel("Adresse e-mail")).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "connexion-telephone");
    }
}
