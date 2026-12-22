using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>
/// P16 of medias.md: the tab « Google » of the page Médias (rule 25; maquette applications-google.html, section 10): files of two applications
/// picked in Google's window, narrowed, one opened, added to a list, copied into the library, then removed from Linkivi.
/// </summary>
[Trait("Category", "E2E")]
[Collection(IntegrationJourneys.Collection)]
public class GoogleMediaTabTests(RunningLinkivi linkivi)
{
    private const string Loaded = "[...document.querySelectorAll('.media-grid img, .viewer img')].every(image => image.complete && image.naturalWidth > 0)";

    [Fact]
    public async Task Files_are_picked_in_the_Google_tab_added_to_a_list_copied_and_removed()
    {
        await IntegrationJourneys.PlugAsync(linkivi, "google", "Google");
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        var dialog = page.GetByRole(AriaRole.Dialog);
        foreach (var app in new[] { "GoogleDrive", "GoogleSlides" })
        {
            await page.GotoAsync($"/settings/apps?add=true&app={app}");
            await dialog.Locator(".store-page-head").GetByRole(AriaRole.Button, new() { Name = "Installer" }).ClickAsync();
            if (app == "GoogleDrive")
            {
                await dialog.GetByRole(AriaRole.Link, new() { Name = "Continuer avec Google" }).ClickAsync();
                await page.Locator("#fake-allow").ClickAsync();
                await Assertions.Expect(page.Locator("[data-google-account]")).ToContainTextAsync("affichage@horizon-sa.example");
            }
            else
            {
                await Assertions.Expect(dialog.Locator(".store-page-head").GetByRole(AriaRole.Button, new() { Name = "Installer" })).ToHaveCountAsync(0);
            }
        }

        await page.GotoAsync("/playlists?new=true");
        await dialog.GetByLabel("Nom").FillAsync("Accueil");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Accueil" })).ToBeVisibleAsync();

        await page.GotoAsync("/media");
        await page.GetByRole(AriaRole.Navigation, new() { Name = "Origine des médias" }).GetByRole(AriaRole.Link, new() { Name = "Google" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-google-state=empty]")).ToContainTextAsync("Aucun fichier choisi");
        await RunningLinkivi.CaptureAsync(page, "medias-google-vide");
        var google = page.Locator("dialog.picker-dialog");
        await OpenPlaceAsync(page, "Mes dossiers", google, mode: "list", folders: "true", parent: "root", owned: "", drives: "false");
        await OpenPlaceAsync(page, "Partagés avec moi", google, mode: "grid", folders: "false", parent: "", owned: "false", drives: "false");
        await OpenPlaceAsync(page, "Drive partagés", google, mode: "list", folders: "true", parent: "", owned: "", drives: "true");

        await page.Locator(".google-places > summary").ClickAsync();
        await RunningLinkivi.CaptureAsync(page, "medias-google-menu");
        await page.SetViewportSizeAsync(375, 812);
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        await RunningLinkivi.CaptureAsync(page, "medias-google-menu-telephone");
        await page.SetViewportSizeAsync(1440, 900);
        await page.Locator(".google-places").GetByRole(AriaRole.Button, new() { Name = "Présentations" }).ClickAsync();
        await page.Locator("[data-google-pick=recent]").ClickAsync();
        await Assertions.Expect(google.GetByRole(AriaRole.Heading)).ToHaveTextAsync("Fichiers récents · présentations");
        await Assertions.Expect(google.GetByLabel("Écran d’accueil")).ToBeVisibleAsync();
        await Assertions.Expect(google.GetByLabel("Façade.jpg")).ToHaveCountAsync(0);
        await google.GetByRole(AriaRole.Button).First.ClickAsync();

        await page.Locator(".google-places > summary").ClickAsync();
        await page.Locator(".google-places").GetByRole(AriaRole.Button, new() { Name = "Tous" }).ClickAsync();
        await page.Locator("[data-google-pick=recent]").ClickAsync();
        await Assertions.Expect(google.GetByRole(AriaRole.Heading)).ToHaveTextAsync("Fichiers récents");
        await Assertions.Expect(google).ToHaveAttributeAsync("data-folders", "false");
        foreach (var name in new[] { "Écran d’accueil", "Nouveaux collègues", "Façade.jpg", "Visite des locaux.mp4", "Plan d’accès.pdf" })
        {
            await google.GetByLabel(name).CheckAsync();
        }

        await Assertions.Expect(google.GetByLabel("Planning des salles")).ToHaveCountAsync(0);
        await google.GetByRole(AriaRole.Button).Last.ClickAsync();
        var cards = page.Locator("[data-google-file]");
        await Assertions.Expect(cards).ToHaveCountAsync(5);
        await page.GetByRole(AriaRole.Link, new() { Name = "Images, vidéos, PDF" }).ClickAsync();
        await Assertions.Expect(cards).ToHaveCountAsync(3);

        await Assertions.Expect(page.Locator(".alert-error:visible")).ToHaveCountAsync(0);
        await page.Locator("[data-google-file=drive-front] .media-open").ClickAsync();
        await Assertions.Expect(dialog).ToContainTextAsync("Google Drive · Image");
        await page.WaitForFunctionAsync(Loaded);
        await RunningLinkivi.CaptureAsync(page, "medias-google-visionneuse");
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Ajouter à une liste…" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Combobox, new() { Name = "Liste" }).And(dialog.Locator(".select-button")).ClickAsync();
        await dialog.GetByRole(AriaRole.Option, new() { Name = "Accueil", Exact = true }).ClickAsync();
        await RunningLinkivi.CaptureAsync(page, "medias-google-ajouter");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Ajouter" }).ClickAsync();
        await Assertions.Expect(page.Locator(".content-row")).ToContainTextAsync("Façade.jpg");

        await page.GotoAsync("/media/google");
        await Assertions.Expect(page.Locator("[data-google-file=drive-front]")).ToContainTextAsync("Dans 1 liste");
        await page.WaitForFunctionAsync(Loaded);
        await RunningLinkivi.CaptureAsync(page, "medias-google");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        await page.ReloadAsync();
        await page.WaitForFunctionAsync(Loaded);
        await RunningLinkivi.CaptureAsync(page, "medias-google-sombre");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });
        await page.SetViewportSizeAsync(375, 812);
        await page.ReloadAsync();
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        await page.WaitForFunctionAsync(Loaded);
        await RunningLinkivi.CaptureAsync(page, "medias-google-telephone");
        await page.SetViewportSizeAsync(1440, 900);

        await page.Locator("[data-google-file=drive-plan] .media-open").ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Copier" }).ClickAsync();
        await Assertions.Expect(page.GetByText("Copie en cours : « Plan d’accès.pdf »")).ToBeVisibleAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Retirer" }).ClickAsync();
        await Assertions.Expect(page.GetByText("Fichier retiré de Linkivi.")).ToBeVisibleAsync();
        await Assertions.Expect(cards).ToHaveCountAsync(4);

        // The copy goes on behind, although the file has been removed.
        await page.GotoAsync("/media");
        for (var i = 0; i < 40 && await page.GetByText("Plan d’accès 2").CountAsync() == 0; i++)
        {
            await page.WaitForTimeoutAsync(500);
            await page.ReloadAsync();
        }

        await Assertions.Expect(page.GetByText("Plan d’accès 2").First).ToBeVisibleAsync();
    }

    /// <summary>Opens a place from the menu, checks what Google's window was asked, and closes it.</summary>
    private static async Task OpenPlaceAsync(IPage page, string place, ILocator google, string mode, string folders, string parent, string owned, string drives)
    {
        await page.Locator(".google-places > summary").ClickAsync();
        await page.Locator(".google-places").GetByRole(AriaRole.Button, new() { Name = place }).ClickAsync();
        await Assertions.Expect(google.GetByRole(AriaRole.Heading)).ToHaveTextAsync(place);
        await Assertions.Expect(page.Locator(".google-places > .menu")).ToBeHiddenAsync();
        foreach (var (name, value) in new[] { ("mode", mode), ("folders", folders), ("parent", parent), ("owned", owned), ("drives", drives) })
        {
            await Assertions.Expect(google).ToHaveAttributeAsync("data-" + name, value);
        }

        await google.GetByRole(AriaRole.Button).First.ClickAsync();
        await Assertions.Expect(google).ToHaveCountAsync(0);
    }
}
