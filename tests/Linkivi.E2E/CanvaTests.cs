using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>
/// The Canva application and the company's Canva account (applications.md, rules 85 to 87; connexions.md, « Compte Canva »): installed from
/// the Store, the account connected through the fake Canva, shown in Réglages › Applications, then disconnected.
/// </summary>
[Trait("Category", "E2E")]
[Collection(IntegrationJourneys.Collection)]
public class CanvaTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task Canva_is_installed_from_the_Store_its_account_connected_then_disconnected()
    {
        await IntegrationJourneys.PlugCanvaAsync(linkivi);
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        var dialog = page.GetByRole(AriaRole.Dialog);
        await page.GotoAsync("/settings/apps");
        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter une application" }).ClickAsync();
        await dialog.Locator(".store-cat", new() { HasText = "Documents" }).ClickAsync();
        await dialog.Locator(".store-name", new() { HasText = "Canva" }).ClickAsync();
        await Assertions.Expect(dialog.Locator(".store-sheet")).ToContainTextAsync("Compte Canva");
        await RunningLinkivi.CaptureAsync(page, "canva-store");
        await dialog.Locator(".store-sheet").GetByRole(AriaRole.Button, new() { Name = "Installer" }).ClickAsync();

        var connect = page.GetByRole(AriaRole.Dialog, new() { Name = "Connecter votre compte Canva" });
        await Assertions.Expect(connect).ToContainTextAsync("Linkivi ne pourra jamais");
        await RunningLinkivi.CaptureAsync(page, "canva-connecter");
        await connect.GetByRole(AriaRole.Link, new() { Name = "Se connecter à Canva" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Autoriser" }).ClickAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Le compte Canva « Horizon SA · Communication » est connecté.");
        var documents = page.GetByRole(AriaRole.List, new() { Name = "Documents" });
        await Assertions.Expect(documents.Locator("[data-canva-account]")).ToContainTextAsync("Horizon SA · Communication");
        await RunningLinkivi.CaptureAsync(page, "canva-compte-connecte");

        await documents.GetByRole(AriaRole.Link, new() { Name = "Déconnecter" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog, new() { Name = "Déconnecter le compte Canva ?" }).GetByRole(AriaRole.Button, new() { Name = "Déconnecter" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Le compte Canva est déconnecté.");
        await Assertions.Expect(documents.Locator("[data-canva-account]")).ToContainTextAsync("Aucun compte Canva connecté");
    }
}
