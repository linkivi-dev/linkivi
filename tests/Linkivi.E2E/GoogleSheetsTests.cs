using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>
/// Google Sheets (applications.md, rule 128): installed from the Store, a spreadsheet picked in the fake Google, its tab and its look chosen
/// with the real drawing beside, then shown by a screen.
/// </summary>
[Trait("Category", "E2E")]
[Collection(IntegrationJourneys.Collection)]
public class GoogleSheetsTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task A_tab_of_a_spreadsheet_is_chosen_drawn_in_the_window_and_shown_by_the_screen()
    {
        await IntegrationJourneys.PlugAsync(linkivi, "google", "Google");
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        var dialog = page.GetByRole(AriaRole.Dialog);
        await page.GotoAsync("/settings/apps?add=true&app=GoogleSheets");
        await Assertions.Expect(dialog.Locator(".store-page")).ToContainTextAsync("Compte Google");
        await RunningLinkivi.CaptureAsync(page, "sheets-store");
        await dialog.Locator(".store-page-head").GetByRole(AriaRole.Button, new() { Name = "Installer" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Continuer avec Google" }).ClickAsync();
        await page.Locator("#fake-allow").ClickAsync();
        await Assertions.Expect(page.Locator("[data-google-account]")).ToContainTextAsync("affichage@horizon-sa.example");
        await RunningLinkivi.CaptureAsync(page, "sheets-reglages");
        await page.GotoAsync("/playlists?new=true");
        await dialog.GetByLabel("Nom").FillAsync("Accueil");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();

        await page.Locator("#apps").GetByRole(AriaRole.Link, new() { Name = "Ajouter : Google Sheets" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-google-state=empty]")).ToContainTextAsync("Aucune feuille choisie");
        await page.Locator("[data-google-pick=recent]").ClickAsync();
        var google = page.Locator("dialog.picker-dialog");
        await google.GetByLabel("Planning des salles").CheckAsync();
        await google.GetByLabel("Chiffres du mois").CheckAsync();
        await google.GetByRole(AriaRole.Button).Last.ClickAsync();
        await Assertions.Expect(page.Locator(".picker-count")).ToHaveTextAsync("2 feuilles");
        await dialog.Locator(".tile", new() { HasText = "Planning des salles" }).ClickAsync();
        await page.WaitForFunctionAsync("[...document.querySelectorAll('.tile-thumb')].every(image => image.complete && image.naturalWidth > 0)");
        await RunningLinkivi.CaptureAsync(page, "sheets-ajouter");
        await dialog.Locator("button[form=add-google]").ClickAsync();

        var drawing = dialog.Locator("[data-sheet-preview] .sheet");
        await Assertions.Expect(drawing).ToContainTextAsync("Point d’équipe");
        await Assertions.Expect(drawing.Locator(".sheet-pill")).ToHaveCountAsync(7);
        await Assertions.Expect(dialog.Locator("[data-sheet-read]")).ToContainTextAsync("Lu aujourd’hui à");
        await SettingsColumn.ChoicesFillAsync(page);
        await RunningLinkivi.CaptureAsync(page, "sheets-fenetre-sombre");
        foreach (var (look, name) in new[] { ("Clair", "clair"), ("Couleur", "couleur"), ("Comme la feuille", "comme-la-feuille") })
        {
            await dialog.GetByText(look, new() { Exact = true }).ClickAsync();
            await RunningLinkivi.CaptureAsync(page, $"sheets-fenetre-{name}");
        }

        await dialog.GetByText("Sombre", new() { Exact = true }).ClickAsync();
        await AccountJourneys.ChooseAsync(dialog, "Onglet", "Semaine");
        await Assertions.Expect(dialog.Locator("[data-sheet-page]")).ToHaveTextAsync(new Regex(@"^· page \d sur 3$"));
        await Assertions.Expect(dialog.Locator("[data-sheet-total]")).ToHaveTextAsync("3 × 15 s = 0:45");
        await dialog.GetByText("Une plage", new() { Exact = true }).ClickAsync();
        await dialog.GetByLabel("Une plage").Last.FillAsync("A1:C3");
        await Assertions.Expect(dialog.Locator("[data-sheet-total]")).ToHaveTextAsync("1 × 15 s = 0:15");
        await AccountJourneys.ChooseAsync(dialog, "Onglet", "Aujourd’hui");
        await dialog.GetByText("Tout le tableau", new() { Exact = true }).ClickAsync();
        await Assertions.Expect(drawing).ToContainTextAsync("Point fournisseur");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();

        var row = page.Locator(".content-row", new() { HasText = "Planning des salles" });
        await Assertions.Expect(row).ToContainTextAsync("Aujourd’hui");
        await Assertions.Expect(row).ToContainTextAsync("0:15");
        await RunningLinkivi.CaptureAsync(page, "sheets-dans-la-liste");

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

        await Assertions.Expect(player.Locator(".sheet")).ToContainTextAsync("Point d’équipe", new() { Timeout = 15_000 });
        await Assertions.Expect(player.Locator(".sheet-foot")).ToContainTextAsync("Mis à jour à");
        await Assertions.Expect(player.Locator(".boot-screen")).ToHaveCountAsync(0, new() { Timeout = 15_000 });
        await RunningLinkivi.CaptureAsync(player, "sheets-player");
        await player.SetViewportSizeAsync(540, 960);
        await player.ReloadAsync();
        await Assertions.Expect(player.Locator(".sheet.is-portrait")).ToContainTextAsync("Point fournisseur", new() { Timeout = 15_000 });
        await Assertions.Expect(player.Locator(".boot-screen")).ToHaveCountAsync(0, new() { Timeout = 15_000 });
        await RunningLinkivi.CaptureAsync(player, "sheets-player-portrait");
    }
}
