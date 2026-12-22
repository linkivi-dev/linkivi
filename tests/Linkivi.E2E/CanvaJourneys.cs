using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>Canva installed from the Store and its account connected through the fake Canva, then a list « Bienvenue » with a design in it.</summary>
internal static class CanvaJourneys
{
    public static async Task InstallAndConnectAsync(IPage page)
    {
        var dialog = page.GetByRole(AriaRole.Dialog);
        await page.GotoAsync("/settings/apps");
        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter une application" }).ClickAsync();
        await dialog.Locator(".store-card .store-name", new() { HasText = "Canva" }).ClickAsync();
        await dialog.Locator(".store-page-head").GetByRole(AriaRole.Button, new() { Name = "Installer" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog, new() { Name = "Connecter votre compte Canva" }).GetByRole(AriaRole.Link, new() { Name = "Se connecter à Canva" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Autoriser" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("est connecté.");
    }

    /// <summary>A new list « Bienvenue », opened, with its add window of Canva.</summary>
    public static async Task NewListAsync(IPage page)
    {
        var dialog = page.GetByRole(AriaRole.Dialog);
        await page.GotoAsync("/playlists");
        await page.GetByRole(AriaRole.Link, new() { Name = "Nouvelle liste" }).ClickAsync();
        await dialog.GetByLabel("Nom").FillAsync("Bienvenue");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();
        await page.Locator("#apps").GetByRole(AriaRole.Link, new() { Name = "Ajouter : Canva" }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Heading, new() { Name = "Choisir un design Canva" })).ToBeVisibleAsync();
    }
}
