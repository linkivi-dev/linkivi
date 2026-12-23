using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>
/// Google Slides and the company's Google account (applications.md, rules 120 to 127; connexions.md, « Compte Google »): installed from the
/// Store, connected through the fake Google, a presentation picked in its window, added to a list, set, then the account disconnected.
/// </summary>
[Trait("Category", "E2E")]
[Collection(IntegrationJourneys.Collection)]
public class GoogleSlidesTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task Google_Slides_is_installed_from_the_Store_its_account_connected_then_disconnected()
    {
        var page = await StartAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        await page.GotoAsync("/settings/apps");
        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter une application" }).ClickAsync();
        await dialog.Locator(".store-cat", new() { HasText = "Documents" }).ClickAsync();
        await dialog.Locator(".store-card .store-name", new() { HasText = "Google Slides" }).ClickAsync();
        await Assertions.Expect(dialog.Locator(".store-page")).ToContainTextAsync("Compte Google");
        await RunningLinkivi.CaptureAsync(page, "google-slides-store");
        await dialog.Locator(".store-page-head").GetByRole(AriaRole.Button, new() { Name = "Installer" }).ClickAsync();

        var connect = page.GetByRole(AriaRole.Dialog, new() { Name = "Connecter votre compte Google" });
        await Assertions.Expect(connect).ToContainTextAsync("Voir vos autres fichiers");
        await RunningLinkivi.CaptureAsync(page, "google-connecter");
        await connect.GetByRole(AriaRole.Link, new() { Name = "Continuer avec Google" }).ClickAsync();
        await page.Locator("#fake-untick").ClickAsync();
        await Assertions.Expect(page.Locator("[data-google-problem]")).ToContainTextAsync("La case d’accès aux fichiers n’a pas été cochée");
        await RunningLinkivi.CaptureAsync(page, "google-case-oubliee");
        await page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Link, new() { Name = "Recommencer" }).ClickAsync();
        await page.Locator("#fake-allow").ClickAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Le compte Google affichage@horizon-sa.example est connecté.");
        await Assertions.Expect(page.Locator("[data-google-account]")).ToContainTextAsync("affichage@horizon-sa.example");
        await RunningLinkivi.CaptureAsync(page, "google-compte-connecte");
        await page.SetViewportSizeAsync(375, 760);
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        await RunningLinkivi.CaptureAsync(page, "google-compte-connecte-telephone");
        await page.SetViewportSizeAsync(1440, 900);

        await page.Locator("[data-google-account] summary").ClickAsync();
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        await RunningLinkivi.CaptureAsync(page, "google-compte-menu-sombre");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });
        await page.Locator("[data-google-account]").GetByRole(AriaRole.Link, new() { Name = "Déconnecter" }).ClickAsync();
        var confirm = page.GetByRole(AriaRole.Dialog, new() { Name = "Déconnecter le compte Google ?" });
        await RunningLinkivi.CaptureAsync(page, "google-deconnecter");
        await confirm.GetByRole(AriaRole.Button, new() { Name = "Déconnecter" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-google-account]")).ToContainTextAsync("Aucun compte connecté");
    }

    [Fact]
    public async Task A_presentation_picked_in_Google_joins_the_list_and_its_slides_are_chosen()
    {
        var page = await StartAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        await page.GotoAsync("/settings/apps?add=true&app=GoogleSlides");
        await dialog.Locator(".store-page-head").GetByRole(AriaRole.Button, new() { Name = "Installer" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Continuer avec Google" }).ClickAsync();
        await page.Locator("#fake-allow").ClickAsync();
        await page.GotoAsync("/playlists");
        await page.GetByRole(AriaRole.Link, new() { Name = "Nouvelle liste" }).ClickAsync();
        await dialog.GetByLabel("Nom").FillAsync("Bienvenue");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();
        await page.Locator("#apps").GetByRole(AriaRole.Link, new() { Name = "Ajouter : Google Slides" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-google-state=empty]")).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "google-aucune-presentation");

        await page.Locator("[data-google-pick=recent]").ClickAsync();
        var google = page.Locator("dialog.picker-dialog");
        await google.GetByLabel("Écran d’accueil").CheckAsync();
        await google.GetByLabel("Portes ouvertes 2027").CheckAsync();
        await google.GetByRole(AriaRole.Button).Last.ClickAsync();
        await Assertions.Expect(page.Locator(".picker-count")).ToHaveTextAsync("2 présentations");
        await dialog.Locator(".tile", new() { HasText = "Portes ouvertes 2027" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-google-warn]")).ToBeVisibleAsync();
        await dialog.Locator(".tile", new() { HasText = "Écran d’accueil" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-google-note]")).ToHaveTextAsync("5 diapositives · 10 s chacune · 0:50");
        await Assertions.Expect(page.Locator("[data-google-warn]")).ToBeHiddenAsync();
        await page.WaitForFunctionAsync("[...document.querySelectorAll('.tile-thumb')].every(image => image.complete && image.naturalWidth > 0)");
        await RunningLinkivi.CaptureAsync(page, "google-ajouter-presentation");
        await dialog.Locator("button[form=add-google]").ClickAsync();

        var row = page.Locator(".content-row", new() { HasText = "Écran d’accueil" });
        await Assertions.Expect(row).ToContainTextAsync("Reprise de Google le", new() { Timeout = 20000 });
        await Assertions.Expect(row.Locator(".content-time")).ToContainTextAsync("0:50");
        await Assertions.Expect(row.Locator("img.content-thumb")).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "google-presentation-dans-la-liste");

        await row.Locator(".content-open").ClickAsync();
        await Assertions.Expect(page.Locator("[data-pages-count]")).ToHaveTextAsync("5 sur 6");
        await SettingsColumn.ChoicesFillAsync(page);
        await RunningLinkivi.CaptureAsync(page, "google-reglages-presentation");
        // The transition plays the next slide that passes: the fifth, left out, is not shown (rule 39 ter).
        await page.Locator(".slide-chip[data-n='4'] button").ClickAsync();
        await dialog.Locator("[data-transition-field]").GetByText("Lent", new() { Exact = true }).ClickAsync();
        await page.Locator(".slide-chip[data-n='4'] button").ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Revoir la transition" }).ClickAsync();
        await Assertions.Expect(page.Locator(".transition-picture")).ToHaveCountAsync(2);
        await Assertions.Expect(page.Locator(".slide-chip.on")).ToHaveAttributeAsync("data-n", "6");
        await Assertions.Expect(page.Locator(".transition-cover")).ToHaveCountAsync(0);
        await dialog.Locator("label", new() { HasText = "Choisies" }).ClickAsync();
        await page.Locator("input[name=Page][value='5']").CheckAsync(new() { Force = true });
        await Assertions.Expect(page.Locator("[data-pages-count]")).ToHaveTextAsync("6 sur 6");
        await RunningLinkivi.CaptureAsync(page, "google-diapositives-choisies");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(dialog).ToBeHiddenAsync();
        await Assertions.Expect(row.Locator(".content-time")).ToContainTextAsync("1:00");
    }

    private async Task<IPage> StartAsync()
    {
        await IntegrationJourneys.PlugAsync(linkivi, "google", "Google");
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        return page;
    }
}
