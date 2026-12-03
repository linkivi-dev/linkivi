using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Linkivi.E2E;

[Trait("Category", "E2E")]
public class OrganizationTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task P5_an_owner_creates_renames_then_deletes_a_zone()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());

        await page.Locator(".account-menu > summary").ClickAsync();
        await page.Locator(".account-menu").GetByRole(AriaRole.Link, new() { Name = "Réglages" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/account$"));
        await page.GetByRole(AriaRole.Navigation, new() { Name = "Réglages" }).GetByRole(AriaRole.Link, new() { Name = "Membres" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/organization/members$"));
        await page.GetByRole(AriaRole.Link, new() { Name = "Zones" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/organization/zones$"));
        await Assertions.Expect(page.GetByText("Une seule zone pour l'instant")).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "zones-defaut");

        await page.GetByRole(AriaRole.Link, new() { Name = "Nouvelle zone" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Nom").FillAsync("Accueil");
        await Assertions.Expect(dialog.Locator(".counter")).ToHaveTextAsync("7 / 60");
        await RunningLinkivi.CaptureAsync(page, "zones-nouvelle");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Nouvelle zone" }).ClickAsync();
        await dialog.GetByLabel("Nom").FillAsync("Siège");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer" }).ClickAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Renommer « Accueil »" }).ClickAsync();
        await dialog.GetByLabel("Nom").FillAsync("siège");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Renommer" }).ClickAsync();
        await Assertions.Expect(dialog.GetByText("Une zone s'appelle déjà « siège ».")).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "zones-nom-pris");
        await dialog.GetByLabel("Nom").FillAsync("Hall");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Renommer" }).ClickAsync();

        var zones = page.GetByRole(AriaRole.List, new() { Name = "Zones" });
        await Assertions.Expect(zones.Locator(".zone-name")).ToHaveTextAsync(["Défaut Zone par défaut", "Hall", "Siège"]);
        await RunningLinkivi.CaptureAsync(page, "zones");

        await page.GetByRole(AriaRole.Link, new() { Name = "Supprimer « Hall »" }).ClickAsync();
        await RunningLinkivi.CaptureAsync(page, "zones-supprimer");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Supprimer" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("Zone supprimée.");
        await Assertions.Expect(zones.Locator(".zone-name")).ToHaveTextAsync(["Défaut Zone par défaut", "Siège"]);
    }

    [Fact]
    public async Task An_owner_changes_the_organization_settings()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await page.GotoAsync("/organization/settings");

        await page.GetByLabel("Durée par défaut d'un contenu").FillAsync("0");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page.GetByText("Entre 1 et 3 600 secondes.")).ToBeVisibleAsync();

        await page.GetByLabel("Nom de l'entreprise", new() { Exact = true }).FillAsync("Horizon Group");
        await page.GetByRole(AriaRole.Combobox, new() { Name = "Fuseau horaire" }).And(page.Locator(".select-button")).ClickAsync();
        await page.GetByRole(AriaRole.Searchbox, new() { Name = "Fuseau horaire" }).FillAsync("Paris");
        await page.GetByRole(AriaRole.Option, new() { Name = "Europe/Paris (UTC+01:00)" }).ClickAsync();
        await page.GetByLabel("Durée par défaut d'un contenu").FillAsync("25");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("Réglages enregistrés.");
        await Assertions.Expect(page.GetByLabel("Nom de l'entreprise", new() { Exact = true })).ToHaveValueAsync("Horizon Group");
        await Assertions.Expect(page.GetByRole(AriaRole.Combobox, new() { Name = "Fuseau horaire" }).And(page.Locator(".select-button"))).ToHaveTextAsync("Europe/Paris (UTC+01:00)");
        await Assertions.Expect(page.GetByLabel("Durée par défaut d'un contenu")).ToHaveValueAsync("25");
        await RunningLinkivi.CaptureAsync(page, "reglages");
    }

    [Fact]
    public async Task On_a_phone_the_menu_opens_from_its_button()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(375, 760);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        var menu = page.GetByRole(AriaRole.Navigation, new() { Name = "Menu principal" });

        await Assertions.Expect(menu).ToBeHiddenAsync();
        await page.Locator(".nav-button").ClickAsync();
        await Assertions.Expect(menu).ToBeVisibleAsync();
        await menu.Locator(".account-menu > summary").ClickAsync();
        await menu.Locator(".account-menu").GetByRole(AriaRole.Link, new() { Name = "Réglages" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Réglages");
        await RunningLinkivi.CaptureAsync(page, "zones-telephone");
    }
}
