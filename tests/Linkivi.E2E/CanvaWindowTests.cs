using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>
/// The window of a Canva content (applications.md, rules 90 to 92; maquette applications-canva, section 5): a page unticked under the preview,
/// the count and the total that follow, « Enregistrer », then « Mettre à jour depuis Canva » and its new pages.
/// </summary>
[Trait("Category", "E2E")]
[Collection(IntegrationJourneys.Collection)]
public class CanvaWindowTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task Pages_are_chosen_in_the_window_of_a_design_then_updated_from_Canva()
    {
        await IntegrationJourneys.PlugCanvaAsync(linkivi);
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        var dialog = page.GetByRole(AriaRole.Dialog);
        await CanvaJourneys.InstallAndConnectAsync(page);
        await CanvaJourneys.NewListAsync(page);
        await dialog.Locator(".tile", new() { HasText = "Bienvenue au Siège" }).ClickAsync();
        await dialog.Locator(".canva-mode-card", new() { HasText = "Image fixe" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Ajouter ce design" }).ClickAsync();
        await Assertions.Expect(dialog).ToContainTextAsync("« Bienvenue au Siège » est prêt", new() { Timeout = 15000 });
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();
        var row = page.Locator(".content-row", new() { HasText = "Bienvenue au Siège" });
        await Assertions.Expect(row).ToContainTextAsync("Exporté le");

        await row.Locator(".content-open").ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Heading, new() { Name = "Bienvenue au Siège" })).ToBeVisibleAsync();
        await Assertions.Expect(dialog.Locator("[data-canva-export-field]")).ToContainTextAsync("Exporté le");
        await Assertions.Expect(dialog.Locator("[data-canva-pages] .slide-chip")).ToHaveCountAsync(6);
        await dialog.GetByLabel("Diffuser la page 4").UncheckAsync();
        await Assertions.Expect(dialog.Locator("[data-pages-count]")).ToHaveTextAsync("5 sur 6");
        await Assertions.Expect(dialog.Locator("[data-total]")).ToHaveTextAsync("0:50");
        await Assertions.Expect(dialog.GetByRole(AriaRole.Radio, new() { Name = "Pages choisies" })).ToBeCheckedAsync();
        await Assertions.Expect(dialog.Locator(".slide-chip[data-n='4']")).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("is-out"));
        await dialog.Locator(".slide-chip[data-n='2'] button").ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-stage-label]")).ToHaveTextAsync("· page 2 sur 6");
        await SettingsColumn.ChoicesFillAsync(page);
        await RunningLinkivi.CaptureAsync(page, "canva-fenetre-contenu");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(row).ToContainTextAsync("5 pages sur 6");
        await Assertions.Expect(row.Locator(".content-time")).ToContainTextAsync("0:50");

        await row.Locator(".content-open").ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Mettre à jour depuis Canva" }).ClickAsync();
        await Assertions.Expect(dialog).ToContainTextAsync(new System.Text.RegularExpressions.Regex("Préparation de « Bienvenue au Siège »|« Bienvenue au Siège » est prêt"));
        await RunningLinkivi.CaptureAsync(page, "canva-mise-a-jour");
        await Assertions.Expect(dialog).ToContainTextAsync("« Bienvenue au Siège » est prêt", new() { Timeout = 15000 });
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();
        await Assertions.Expect(row).Not.ToContainTextAsync("Mise à jour", new() { Timeout = 15000 });
        await Assertions.Expect(row).ToContainTextAsync("5 pages sur 6");
        await RunningLinkivi.CaptureAsync(page, "canva-apres-mise-a-jour");

        await row.Locator(".content-open").ClickAsync();
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Changer de design…" }).ClickAsync();
        await dialog.Locator(".tile", new() { HasText = "Accueil — semaine 50" }).ClickAsync();
        await dialog.Locator(".canva-mode-card", new() { HasText = "Image fixe" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Utiliser ce design" }).ClickAsync();
        await Assertions.Expect(dialog).ToContainTextAsync("est prêt", new() { Timeout = 15000 });
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Ouvrir le contenu" }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Heading, new() { Name = "Accueil — semaine 50" })).ToBeVisibleAsync();
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Annuler" }).ClickAsync();
        var changed = page.Locator(".content-row", new() { HasText = "Accueil — semaine 50" });
        await Assertions.Expect(changed).ToContainTextAsync("4 pages", new() { Timeout = 15000 });
        await Assertions.Expect(changed).Not.ToContainTextAsync("Mise à jour", new() { Timeout = 15000 });
        await Assertions.Expect(changed.Locator(".content-time")).ToContainTextAsync("0:40");
    }
}
