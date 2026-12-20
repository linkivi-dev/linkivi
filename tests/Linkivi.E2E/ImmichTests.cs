using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>
/// The Immich application and the company's Immich server (applications.md, rules 103 to 107 and 117; connexions.md, « Serveur Immich »):
/// installed from the Store, the server tested then connected through the fake Immich, shown in Réglages › Applications with
/// « Mise à jour automatique », then disconnected.
/// </summary>
[Trait("Category", "E2E")]
[Collection(IntegrationJourneys.Collection)]
public class ImmichTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task Immich_is_installed_from_the_Store_its_server_tested_connected_then_disconnected()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        var dialog = page.GetByRole(AriaRole.Dialog);
        await page.GotoAsync("/settings/apps");
        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter une application" }).ClickAsync();
        await dialog.Locator(".store-cat", new() { HasText = "Médias" }).ClickAsync();
        await dialog.Locator(".store-name", new() { HasText = "Immich" }).ClickAsync();
        await RunningLinkivi.CaptureAsync(page, "immich-store");
        await dialog.Locator(".store-sheet").GetByRole(AriaRole.Button, new() { Name = "Installer" }).ClickAsync();

        var connect = page.GetByRole(AriaRole.Dialog, new() { Name = "Connecter votre serveur Immich" });
        await connect.GetByLabel("Adresse du serveur").FillAsync("https://photos.horizon-sa.ch");
        await connect.GetByLabel("Clé d’API").FillAsync("cle-de-demonstration");
        await connect.GetByRole(AriaRole.Button, new() { Name = "Tester" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-immich-test]")).ToContainTextAsync("Connexion réussie.");
        await RunningLinkivi.CaptureAsync(page, "immich-tester");
        await page.GetByRole(AriaRole.Dialog, new() { Name = "Connecter votre serveur Immich" })
            .GetByRole(AriaRole.Button, new() { Name = "Connecter", Exact = true }).ClickAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Serveur Immich connecté : photos.horizon-sa.ch.");
        await Assertions.Expect(page.Locator("[data-immich-server]")).ToContainTextAsync("photos.horizon-sa.ch");
        await Assertions.Expect(page.Locator("[data-immich-auto]")).ToHaveAttributeAsync("data-immich-auto", "on");
        await RunningLinkivi.CaptureAsync(page, "immich-serveur-connecte");

        await page.Locator("[data-immich-server]").GetByRole(AriaRole.Link, new() { Name = "Déconnecter" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog, new() { Name = "Déconnecter le serveur Immich ?" }).GetByRole(AriaRole.Button, new() { Name = "Déconnecter" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Le serveur Immich est déconnecté.");
        await Assertions.Expect(page.Locator("[data-immich-server]")).ToContainTextAsync("Aucun serveur Immich connecté");
    }
}
