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
        await dialog.Locator(".store-card .store-name", new() { HasText = "Canva" }).ClickAsync();
        await Assertions.Expect(dialog.Locator(".store-page")).ToContainTextAsync("Compte Canva");
        await RunningLinkivi.CaptureAsync(page, "canva-store");
        await dialog.Locator(".store-page-head").GetByRole(AriaRole.Button, new() { Name = "Installer" }).ClickAsync();

        var connect = page.GetByRole(AriaRole.Dialog, new() { Name = "Connecter votre compte Canva" });
        await Assertions.Expect(connect).ToContainTextAsync("Linkivi ne pourra jamais");
        await RunningLinkivi.CaptureAsync(page, "canva-connecter");
        await connect.GetByRole(AriaRole.Link, new() { Name = "Se connecter à Canva" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Autoriser" }).ClickAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Le compte Canva « Horizon SA · Communication » est connecté.");
        var account = page.Locator("[data-canva-account]");
        await Assertions.Expect(account).ToContainTextAsync("Horizon SA · Communication");
        await RunningLinkivi.CaptureAsync(page, "canva-compte-connecte");

        await account.Locator("summary").ClickAsync();
        await RunningLinkivi.CaptureAsync(page, "canva-compte-menu");
        await account.GetByRole(AriaRole.Link, new() { Name = "Déconnecter" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog, new() { Name = "Déconnecter le compte Canva ?" }).GetByRole(AriaRole.Button, new() { Name = "Déconnecter" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Le compte Canva est déconnecté.");
        await Assertions.Expect(account).ToContainTextAsync("Aucun compte connecté");
    }

    /// <summary>
    /// « Ajouter un design dans une liste » (applications.md, rules 88 to 90; maquette section 4 and 6): the window of the account's designs,
    /// a design chosen, its pages exported in the background, then the row with its pages and the date of the export.
    /// </summary>
    [Fact]
    public async Task A_design_is_chosen_in_the_add_window_and_its_pages_join_the_list()
    {
        await IntegrationJourneys.PlugCanvaAsync(linkivi);
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        var dialog = page.GetByRole(AriaRole.Dialog);
        await CanvaJourneys.InstallAndConnectAsync(page);
        await CanvaJourneys.NewListAsync(page);
        await Assertions.Expect(dialog.Locator(".picker-count")).ToHaveTextAsync("4 designs");
        await Assertions.Expect(dialog.Locator("[data-canva-path]")).ToHaveTextAsync("Tous les projets");
        await dialog.Locator("[data-canva-folder]", new() { HasText = "Événements" }).Locator(".folder-open").ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-canva-path]")).ToContainTextAsync("Événements");
        await Assertions.Expect(dialog.Locator("[data-canva-folder]", new() { HasText = "Salons" })).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "canva-dossiers");
        await dialog.Locator("[data-canva-path] a", new() { HasText = "Tous les projets" }).ClickAsync();
        await Assertions.Expect(dialog.Locator(".picker-count")).ToHaveTextAsync("4 designs");
        await dialog.Locator(".tile", new() { HasText = "Portes ouvertes" }).ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-canva-warn]")).ToContainTextAsync("montré en entier sur les écrans en paysage");
        await dialog.Locator(".tile", new() { HasText = "Bienvenue au Siège" }).ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-picker-chosen]")).ToHaveTextAsync("Bienvenue au Siège");
        await Assertions.Expect(dialog.Locator("[data-canva-note]")).ToHaveTextAsync("6 pages · 10 s chacune · 1:00");
        await Assertions.Expect(dialog.Locator("[data-canva-warn]")).ToBeHiddenAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Button, new() { Name = "Ajouter ce design" })).ToBeDisabledAsync();
        await dialog.Locator(".canva-mode-card", new() { HasText = "Image fixe" }).ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-still-note]")).ToHaveTextAsync("Une image par page, sans animation · 6 pages · 10 s chacune · 1:00");
        await RunningLinkivi.CaptureAsync(page, "canva-ajouter-design");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Ajouter ce design" }).ClickAsync();
        await ReadyAsync(page, "Bienvenue au Siège", "canva-preparation-pret");

        var row = page.Locator(".content-row", new() { HasText = "Bienvenue au Siège" });
        await Assertions.Expect(row).ToContainTextAsync("6 pages");
        await page.ReloadAsync();
        await Assertions.Expect(row).ToContainTextAsync("Exporté le", new() { Timeout = 15000 });
        await Assertions.Expect(row).ToContainTextAsync("10 s chacune");
        await Assertions.Expect(row.Locator(".content-time")).ToContainTextAsync("1:00");
        await Assertions.Expect(row.Locator("img.content-thumb")).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "canva-design-dans-la-liste");
    }

    /// <summary>« Animé » (applications.md, rule 99): the design chosen becomes one video, which the row and the window of the content say.</summary>
    [Fact]
    public async Task A_design_chosen_animated_joins_the_list_as_a_video()
    {
        await IntegrationJourneys.PlugCanvaAsync(linkivi);
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        var dialog = page.GetByRole(AriaRole.Dialog);
        await CanvaJourneys.InstallAndConnectAsync(page);
        await CanvaJourneys.NewListAsync(page);
        await Assertions.Expect(dialog.Locator("[data-canva-choice] input[value=animated]")).ToBeDisabledAsync();
        await dialog.Locator(".tile", new() { HasText = "Accueil — semaine 50" }).ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-canva-note]")).ToHaveTextAsync("4 pages · 10 s chacune · 0:40");
        await Assertions.Expect(dialog.Locator("[data-canva-choice] input[value=animated]")).ToBeEnabledAsync();
        await dialog.Locator(".canva-mode-card", new() { HasText = "Animé" }).ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-canva-note]")).ToHaveTextAsync("Vidéo, avec les animations de Canva");
        await RunningLinkivi.CaptureAsync(page, "canva-ajouter-anime");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Ajouter ce design" }).ClickAsync();
        await ReadyAsync(page, "Accueil — semaine 50", "canva-preparation-anime-pret");

        var row = page.Locator(".content-row", new() { HasText = "Accueil — semaine 50" });
        await Assertions.Expect(row).ToBeVisibleAsync();
        await page.ReloadAsync();
        await Assertions.Expect(row).ToContainTextAsync("Exporté le", new() { Timeout = 15000 });
        await Assertions.Expect(row.Locator("[data-canva-kind]")).ToHaveTextAsync("Animé");
        await RunningLinkivi.CaptureAsync(page, "canva-ligne-anime");
        await row.Locator(".content-open").ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-canva-mode] input[value=animated]")).ToBeCheckedAsync();
        await dialog.Locator(".canva-mode-card", new() { HasText = "Image fixe" }).ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-mode-change=still]")).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "canva-contenu-anime");
    }

    /// <summary>The window « Préparation » (applications.md, rule 102) says the design is ready, then « Terminé » closes it.</summary>
    private static async Task ReadyAsync(IPage page, string title, string capture)
    {
        var window = page.GetByRole(AriaRole.Dialog);
        await Assertions.Expect(window).ToContainTextAsync($"« {title} » est prêt", new() { Timeout = 15000 });
        await RunningLinkivi.CaptureAsync(page, capture);
        await window.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();
        await Assertions.Expect(window).ToBeHiddenAsync();
    }
}
