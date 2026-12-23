using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>
/// Images of Canva, Immich and Google Drive in the Image and Diaporama images applications (applications.md, rules 131 to 137, parcours P14): chosen from
/// tab to tab in one window, prepared in the list, then set in the windows of the slideshow and of the image.
/// </summary>
[Trait("Category", "E2E")]
[Collection(IntegrationJourneys.Collection)]
public class PickedSourcesTests(RunningLinkivi linkivi)
{
    private const string Loaded = "[...document.querySelectorAll('.modal img')].every(image => !image.checkVisibility() || (image.complete && image.naturalWidth > 0))";

    [Fact]
    public async Task A_slideshow_mixes_the_three_sources_and_an_image_keeps_one_page_of_a_design()
    {
        await IntegrationJourneys.PlugAsync(linkivi, "google", "Google");
        await IntegrationJourneys.PlugAsync(linkivi, "canva", "Canva");
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await CanvaJourneys.InstallAndConnectAsync(page);
        await ConnectImmichAndDriveAsync(page);
        var dialog = page.GetByRole(AriaRole.Dialog);
        await page.GotoAsync("/playlists?new=true");
        await dialog.GetByLabel("Nom").FillAsync("Accueil");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();
        var tabs = dialog.Locator(".picker-sources");
        var tray = dialog.Locator("[data-picker-tray] li");

        await page.Locator("#apps").GetByRole(AriaRole.Link, new() { Name = "Ajouter : Diaporama d’images" }).ClickAsync();
        await Assertions.Expect(tabs.GetByRole(AriaRole.Link, new() { Name = "Canva" })).ToHaveAttributeAsync("aria-current", "page");
        await dialog.Locator(".tile", new() { HasText = "Accueil — semaine 50" }).ClickAsync();
        await Assertions.Expect(tray).ToHaveCountAsync(1);
        await tabs.GetByRole(AriaRole.Link, new() { Name = "Immich" }).ClickAsync();
        await dialog.Locator("[data-immich-album]", new() { HasText = "Équipes" }).Locator(".media-open").ClickAsync();
        await dialog.Locator(".tile").Nth(1).ClickAsync();
        await dialog.Locator(".tile").Nth(2).ClickAsync();
        await Assertions.Expect(tray).ToHaveCountAsync(3);
        await page.WaitForFunctionAsync(Loaded);
        await RunningLinkivi.CaptureAsync(page, "sources-diaporama-immich");
        await tabs.GetByRole(AriaRole.Link, new() { Name = "Google Drive" }).ClickAsync();
        await PickInGoogleAsync(page, "Façade.jpg", "Hall.png");
        await Assertions.Expect(tray).ToHaveCountAsync(5);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Retirer Hall du choix" }).ClickAsync();
        await Assertions.Expect(tray).ToHaveCountAsync(4);
        await Assertions.Expect(tabs.GetByRole(AriaRole.Link, new() { Name = "Immich" }).Locator(".count-pill")).ToHaveTextAsync("2");
        await Assertions.Expect(dialog.Locator("[data-picker-chosen]")).ToContainTextAsync("7");
        await page.WaitForFunctionAsync(Loaded);
        await RunningLinkivi.CaptureAsync(page, "sources-diaporama-drive");
        await dialog.Locator("[data-picker-add]").ClickAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Status).Filter(new() { HasText = "Linkivi copie les fichiers" })).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "sources-liste-preparation");
        var row = page.Locator(".content-row").First;
        await Assertions.Expect(row).Not.ToContainTextAsync("Préparation", new() { Timeout = 60_000 });
        await Assertions.Expect(row).ToContainTextAsync("7 images");
        await row.Locator("a.content-open").ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-slides] > li")).ToHaveCountAsync(7);
        await Assertions.Expect(dialog.Locator("[data-slide-position]")).ToContainTextAsync("1 / 7");
        await dialog.Locator("[data-slides] > li").Nth(4).GetByRole(AriaRole.Button).ClickAsync();
        await Assertions.Expect(dialog.Locator(".slide-panel:visible [data-source-block=immich]")).ToContainTextAsync("Copié le");
        await page.WaitForFunctionAsync(Loaded);
        await RunningLinkivi.CaptureAsync(page, "sources-diaporama-fenetre");
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Annuler" }).ClickAsync();

        await page.Locator("#apps").GetByRole(AriaRole.Link, new() { Name = "Ajouter : Image", Exact = true }).ClickAsync();
        await tabs.GetByRole(AriaRole.Link, new() { Name = "Canva" }).ClickAsync();
        await dialog.Locator(".tile", new() { HasText = "Bienvenue au Siège" }).ClickAsync();
        await dialog.Locator("[data-page-step='1']").ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-picker-page]")).ToContainTextAsync("Page 2 sur 6");
        await page.WaitForFunctionAsync(Loaded);
        await RunningLinkivi.CaptureAsync(page, "sources-image-canva");
        await dialog.Locator("[data-picker-add]").ClickAsync();
        var image = page.Locator(".content-row", new() { HasText = "Bienvenue au Siège · 2" });
        await Assertions.Expect(image).Not.ToContainTextAsync("Préparation", new() { Timeout = 60_000 });
        await image.Locator("a.content-open").ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-source-block=canva]")).ToContainTextAsync("Page 2 sur 6");
        await page.WaitForFunctionAsync(Loaded);
        await RunningLinkivi.CaptureAsync(page, "sources-image-fenetre");
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Annuler" }).ClickAsync();

        await page.Locator("#apps").GetByRole(AriaRole.Link, new() { Name = "Ajouter : Vidéo", Exact = true }).ClickAsync();
        await tabs.GetByRole(AriaRole.Link, new() { Name = "Immich" }).ClickAsync();
        await dialog.Locator("[data-immich-album]", new() { HasText = "Équipes" }).Locator(".media-open").ClickAsync();
        await dialog.Locator(".tile").First.DblClickAsync();
        var video = page.Locator(".content-row").Last;
        await Assertions.Expect(video).ToContainTextAsync("Vidéo");
        await video.Locator("a.content-open").ClickAsync();
        await RunningLinkivi.CaptureAsync(page, "sources-video-fenetre");
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Annuler" }).ClickAsync();
        await Assertions.Expect(video).Not.ToContainTextAsync("Préparation", new() { Timeout = 60_000 });
        await Assertions.Expect(video.Locator(".content-time")).ToContainTextAsync("0:");
        await RunningLinkivi.CaptureAsync(page, "sources-liste-prete");

        await page.Locator("#apps").GetByRole(AriaRole.Link, new() { Name = "Ajouter : Image", Exact = true }).ClickAsync();
        await page.SetViewportSizeAsync(375, 760);
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        await RunningLinkivi.CaptureAsync(page, "sources-telephone");
    }

    private static async Task ConnectImmichAndDriveAsync(IPage page)
    {
        var dialog = page.GetByRole(AriaRole.Dialog);
        await page.GotoAsync("/settings/apps?add=true&app=Immich");
        await dialog.Locator(".store-page-head").GetByRole(AriaRole.Button, new() { Name = "Installer" }).ClickAsync();
        await dialog.GetByLabel("Adresse du serveur").FillAsync("https://photos.horizon-sa.ch");
        await dialog.GetByLabel("Clé d’API").FillAsync("cle-de-demonstration");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Serveur Immich connecté");
        await page.GotoAsync("/settings/apps?add=true&app=GoogleDrive");
        await dialog.Locator(".store-page-head").GetByRole(AriaRole.Button, new() { Name = "Installer" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Continuer avec Google" }).ClickAsync();
        await page.Locator("#fake-allow").ClickAsync();
        await Assertions.Expect(page.Locator("[data-google-account]")).ToContainTextAsync("affichage@horizon-sa.example");
    }

    private static async Task PickInGoogleAsync(IPage page, params string[] files)
    {
        await page.Locator("[data-google-pick=recent]").ClickAsync();
        var google = page.Locator("dialog.picker-dialog");
        foreach (var file in files)
        {
            await google.GetByLabel(file).CheckAsync();
        }

        await google.GetByRole(AriaRole.Button).Last.ClickAsync();
    }
}
