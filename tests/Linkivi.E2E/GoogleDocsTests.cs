using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>
/// Google Docs (applications.md, rules 129 to 129 quater): installed from the Store, a document picked in the fake Google, shown in the three
/// ways with the real drawing beside, then by a screen.
/// </summary>
[Trait("Category", "E2E")]
[Collection(IntegrationJourneys.Collection)]
public class GoogleDocsTests(RunningLinkivi linkivi)
{
    private const string Loaded = "[...document.querySelectorAll('.document-view.is-on img, .document-strip img')].slice(0, 2).every(image => image.complete && image.naturalWidth > 0)";

    [Fact]
    public async Task A_document_is_added_shown_in_three_ways_in_its_window_and_by_the_screen()
    {
        await IntegrationJourneys.PlugAsync(linkivi, "google", "Google");
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        var dialog = page.GetByRole(AriaRole.Dialog);
        await page.GotoAsync("/settings/apps?add=true&app=GoogleDocs");
        await Assertions.Expect(dialog.Locator(".store-page")).ToContainTextAsync("Compte Google");
        await RunningLinkivi.CaptureAsync(page, "docs-store");
        await dialog.Locator(".store-page-head").GetByRole(AriaRole.Button, new() { Name = "Installer" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Continuer avec Google" }).ClickAsync();
        await page.Locator("#fake-allow").ClickAsync();
        await Assertions.Expect(page.Locator("[data-google-account]")).ToContainTextAsync("affichage@horizon-sa.example");
        await RunningLinkivi.CaptureAsync(page, "docs-reglages");
        await page.GotoAsync("/playlists?new=true");
        await dialog.GetByLabel("Nom").FillAsync("Accueil");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();

        await page.Locator("#apps").GetByRole(AriaRole.Link, new() { Name = "Ajouter : Google Docs" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-google-state=empty]")).ToContainTextAsync("Aucun document choisi");
        await page.Locator("[data-google-pick=recent]").ClickAsync();
        var google = page.Locator("dialog.picker-dialog");
        await google.GetByLabel("Informations internes").CheckAsync();
        await google.GetByLabel("Consignes de visite").CheckAsync();
        await google.GetByRole(AriaRole.Button).Last.ClickAsync();
        await Assertions.Expect(page.Locator(".picker-count")).ToHaveTextAsync("2 documents");
        await dialog.Locator(".tile", new() { HasText = "Informations internes" }).ClickAsync();
        await page.WaitForFunctionAsync("[...document.querySelectorAll('.tile-thumb')].every(image => image.complete && image.naturalWidth > 0)");
        await RunningLinkivi.CaptureAsync(page, "docs-ajouter");
        await dialog.Locator("button[form=add-google]").ClickAsync();

        var row = page.Locator(".content-row", new() { HasText = "Informations internes" });
        await Assertions.Expect(row).ToContainTextAsync("3 pages", new() { Timeout = 20_000 });
        await Assertions.Expect(row).ToContainTextAsync("Défilement");
        await RunningLinkivi.CaptureAsync(page, "docs-dans-la-liste");
        await row.GetByRole(AriaRole.Link, new() { Name = "Informations internes" }).First.ClickAsync();
        var stage = dialog.Locator("[data-document-preview]");
        await Assertions.Expect(stage.Locator(".document-strip .document-page")).ToHaveCountAsync(3);
        await page.WaitForFunctionAsync(Loaded);
        await Assertions.Expect(dialog.Locator("[data-document-speed]")).ToHaveTextAsync(new Regex(@"^\d:\d\d$"));
        var normal = await dialog.Locator("[data-document-speed]").InnerTextAsync();
        await SettingsColumn.ChoicesFillAsync(page);
        await RunningLinkivi.CaptureAsync(page, "docs-fenetre-defilement");
        await dialog.GetByText("Rapide", new() { Exact = true }).ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-document-speed]")).Not.ToHaveTextAsync(normal);
        await dialog.GetByText("Couper les marges blanches", new() { Exact = true }).ClickAsync();
        await page.WaitForFunctionAsync(Loaded);
        await RunningLinkivi.CaptureAsync(page, "docs-fenetre-marges");
        await dialog.GetByText("Couper les marges blanches", new() { Exact = true }).ClickAsync();
        await dialog.GetByText("Deux pages", new() { Exact = true }).ClickAsync();
        await Assertions.Expect(stage.Locator(".document-view.is-on .document-page")).ToHaveCountAsync(2);
        await Assertions.Expect(dialog.Locator("[data-document-total]")).ToHaveTextAsync("0:40");
        await page.WaitForFunctionAsync(Loaded);
        await page.WaitForTimeoutAsync(700);
        await RunningLinkivi.CaptureAsync(page, "docs-fenetre-deux-pages");
        await stage.ClickAsync();
        await Assertions.Expect(stage.Locator(".document-view.is-on .document-page")).ToHaveCountAsync(1);
        await dialog.GetByText("Une page", new() { Exact = true }).ClickAsync();
        await dialog.GetByText("Clair", new() { Exact = true }).ClickAsync();
        await Assertions.Expect(stage.Locator(".document-view.is-on .document-page")).ToHaveCountAsync(1);
        await Assertions.Expect(dialog.Locator("[data-document-total]")).ToHaveTextAsync("1:00");
        await page.WaitForFunctionAsync(Loaded);
        await page.WaitForTimeoutAsync(700);
        await RunningLinkivi.CaptureAsync(page, "docs-fenetre-une-page");
        await dialog.GetByText("Défilement", new() { Exact = true }).ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(row).ToContainTextAsync("Défilement");

        var player = await linkivi.NewPageAsync("fr-CH");
        await player.SetViewportSizeAsync(1280, 720);
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await page.GotoAsync("/screens?connect=true");
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync("Accueil 1");
        await AccountJourneys.ChooseAsync(dialog, "Liste diffusée", "Accueil");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();

        await Assertions.Expect(player.Locator(".page-layer.visible .document-strip .document-page")).ToHaveCountAsync(3, new() { Timeout = 20_000 });
        await Assertions.Expect(player.Locator(".boot-screen")).ToHaveCountAsync(0, new() { Timeout = 15_000 });
        await RunningLinkivi.CaptureAsync(player, "docs-player");
        const string Moved = "new DOMMatrix(getComputedStyle(document.querySelector('.document-strip')).transform).f";
        await player.WaitForFunctionAsync($"{Moved} < -100", null, new() { Timeout = 20_000 });
        await RunningLinkivi.CaptureAsync(player, "docs-player-defile");
        await player.SetViewportSizeAsync(540, 960);
        await player.ReloadAsync();
        await Assertions.Expect(player.Locator(".page-layer.visible .document-strip .document-page")).ToHaveCountAsync(3, new() { Timeout = 20_000 });
        await Assertions.Expect(player.Locator(".boot-screen")).ToHaveCountAsync(0, new() { Timeout = 15_000 });
        await RunningLinkivi.CaptureAsync(player, "docs-player-portrait");
    }
}
