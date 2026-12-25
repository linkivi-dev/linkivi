using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>
/// The Page HTML application (applications.md, rules 139 to 150): announced with « Pro » in Essentiel, installed from the Store in Pro, a page
/// written beside its preview from a list, another imported, both shown by the screen.
/// </summary>
[Trait("Category", "E2E")]
public class HtmlPageTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task A_page_written_from_a_model_and_an_imported_one_are_shown_by_the_screen()
    {
        var email = AccountJourneys.NewEmail();
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, email);
        var dialog = page.GetByRole(AriaRole.Dialog);

        await page.GotoAsync("/settings/apps?add=true");
        var card = dialog.Locator(".store-card", new() { HasText = "Page HTML" });
        await Assertions.Expect(card.Locator(".plan-pro")).ToHaveTextAsync("Pro");
        await card.ScrollIntoViewIfNeededAsync();
        await RunningLinkivi.CaptureAsync(page, "page-html-store-essentiel");
        await card.Locator(".store-name").ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Link, new() { Name = "Voir les offres" })).ToHaveAttributeAsync("href", "/organization/offer");
        await Assertions.Expect(dialog.Locator(".store-page-head").GetByRole(AriaRole.Button, new() { Name = "Installer" })).ToHaveCountAsync(0);
        await RunningLinkivi.CaptureAsync(page, "page-html-fiche-essentiel");

        await linkivi.GiveOfferAsync(email, "Pro");
        await page.ReloadAsync();
        await dialog.Locator(".store-page-head").GetByRole(AriaRole.Button, new() { Name = "Installer" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("« Page HTML » est installée.");
        await page.GotoAsync("/playlists?new=true");
        await dialog.GetByLabel("Nom").FillAsync("Accueil");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter : Page HTML" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Nouvelle page" }).ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-model]")).ToHaveCountAsync(34);
        var announcement = dialog.GetByRole(AriaRole.Link, new() { Name = "Annonce", Exact = true });
        await announcement.HoverAsync();
        await Assertions.Expect(announcement.FrameLocator("iframe").Locator("h1")).ToHaveTextAsync("Portes ouvertes");
        await page.Mouse.MoveAsync(0, 0);
        await Assertions.Expect(announcement.Locator("iframe")).ToHaveCountAsync(0);
        await RunningLinkivi.CaptureAsync(page, "page-html-commencer");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Ambiance" }).ClickAsync();
        await Assertions.Expect(announcement).ToBeHiddenAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Link, new() { Name = "Page vide" })).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "page-html-rubrique");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Tous" }).ClickAsync();

        await announcement.ClickAsync();
        var code = dialog.GetByLabel("Code HTML");
        var preview = dialog.Locator("[data-stage] iframe").Last.ContentFrame;
        await Assertions.Expect(preview.Locator("h1")).ToHaveTextAsync("Portes ouvertes");
        await code.FillAsync((await code.InputValueAsync()).Replace("Portes ouvertes", "Visite du site", StringComparison.Ordinal));
        await Assertions.Expect(preview.Locator("h1")).ToHaveTextAsync("Visite du site");
        await Assertions.Expect(dialog.Locator("[data-state]")).ToHaveTextAsync("Aucune erreur");
        await page.WaitForTimeoutAsync(1000);
        await RunningLinkivi.CaptureAsync(page, "page-html-editeur");
        await dialog.GetByRole(AriaRole.Tab, new() { Name = "JavaScript" }).ClickAsync();
        await dialog.GetByLabel("Code JavaScript").FillAsync("const a = 1;\nafficher();");
        await Assertions.Expect(dialog.Locator("[data-state]")).ToHaveTextAsync("Ligne 2 : « afficher » n’existe pas.");
        await RunningLinkivi.CaptureAsync(page, "page-html-erreur");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Changer de modèle" }).ClickAsync();
        var models = page.Locator("[data-models]");
        await RunningLinkivi.CaptureAsync(page, "page-html-changer");
        await models.GetByRole(AriaRole.Link, new() { Name = "Compte à rebours" }).ClickAsync();
        await Assertions.Expect(models).ToBeHiddenAsync();
        await Assertions.Expect(dialog.GetByLabel("Code JavaScript")).ToHaveValueAsync(new Regex("Lancement de la nouvelle gamme"));
        await Assertions.Expect(preview.Locator("strong")).ToHaveCountAsync(4);
        await Assertions.Expect(dialog.GetByLabel("Nom de la page")).ToHaveValueAsync("Compte à rebours");
        await RunningLinkivi.CaptureAsync(page, "page-html-autre-modele");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Reprendre mon code" }).ClickAsync();
        await Assertions.Expect(code).ToHaveValueAsync(new Regex("Visite du site"));
        await Assertions.Expect(dialog.Locator("[data-model-name]")).ToHaveTextAsync("Annonce");
        await dialog.GetByRole(AriaRole.Tab, new() { Name = "JavaScript" }).ClickAsync();
        await dialog.GetByLabel("Code JavaScript").FillAsync("");
        await dialog.GetByLabel("Nom de la page").FillAsync("");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-state]")).ToContainTextAsync("Donnez un nom à la page.");
        await dialog.GetByLabel("Nom de la page").FillAsync("Visite");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        var row = page.Locator(".content-row");
        await Assertions.Expect(row).ToContainTextAsync("Visite");
        await Assertions.Expect(row.FrameLocator(".html-thumb iframe").Locator("h1")).ToHaveTextAsync("Visite du site");
        await RunningLinkivi.CaptureAsync(page, "page-html-liste");

        var list = new Uri(page.Url).AbsolutePath;
        await page.GotoAsync(list + "?add=html-page");
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Nouvelle page" }).ClickAsync();
        await dialog.Locator("[data-import-file]").SetInputFilesAsync(new FilePayload { Name = "sans-page.zip", MimeType = "application/zip", Buffer = Zip(("image.svg", Logo)) });
        await Assertions.Expect(dialog.Locator("[data-refused]")).ToContainTextAsync("Il manque le fichier index.html.");
        await dialog.Locator("[data-import-file]").SetInputFilesAsync(new FilePayload
        {
            Name = "journee-securite.zip",
            MimeType = "application/zip",
            Buffer = Zip(
                ("site/index.html", "<!DOCTYPE html><html><head><link rel='stylesheet' href='css/style.css'></head><body><h1>Journée sécurité</h1><img src='img/logo.svg'><script src='app.js'></script></body></html>"),
                ("site/css/style.css", "body{margin:0;background:#cae9ff url(\"../img/logo.svg\") no-repeat;font-family:sans-serif}img{width:200px}"),
                ("site/img/logo.svg", Logo),
                ("site/app.js", "document.querySelector('h1').dataset.ready = 'oui';")),
        });
        await Assertions.Expect(dialog.GetByLabel("Nom de la page")).ToHaveValueAsync("journee-securite");
        await dialog.GetByLabel("Nom de la page").FillAsync("Journée sécurité");
        await RunningLinkivi.CaptureAsync(page, "page-html-importer");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Importer" }).ClickAsync();
        await Assertions.Expect(row).ToHaveCountAsync(2);
        await Assertions.Expect(row.Nth(1)).ToContainTextAsync("Journée sécurité");

        await page.GotoAsync(list + "?add=html-page");
        await dialog.Locator("label.tile", new() { HasText = "Visite" }).ClickAsync();
        await dialog.Locator("label.tile", new() { HasText = "Journée sécurité" }).ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-picker-chosen]")).ToContainTextAsync("Pages choisies : 2");
        await page.WaitForTimeoutAsync(800);
        await RunningLinkivi.CaptureAsync(page, "page-html-choisir");
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Annuler" }).ClickAsync();
        await row.First.GetByRole(AriaRole.Link, new() { Name = "Visite" }).First.ClickAsync();
        await Assertions.Expect(dialog.FrameLocator("[data-page-preview] iframe").Locator("h1")).ToHaveTextAsync("Visite du site");
        await page.WaitForTimeoutAsync(1000);
        await RunningLinkivi.CaptureAsync(page, "page-html-contenu");
        await dialog.GetByText("Recharger la page à chaque passage").ClickAsync();
        await dialog.GetByLabel("Durée", new() { Exact = true }).FillAsync("0:05");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();

        await page.GotoAsync("/media");
        await page.GetByRole(AriaRole.Link, new() { Name = "Pages HTML" }).ClickAsync();
        var cards = page.GetByTestId("html-page-card");
        await Assertions.Expect(cards).ToHaveCountAsync(2);
        await Assertions.Expect(cards.First).ToContainTextAsync("Dans 1 liste");
        await page.WaitForTimeoutAsync(800);
        await RunningLinkivi.CaptureAsync(page, "page-html-onglet");
        await page.SetViewportSizeAsync(375, 760);
        await page.GotoAsync("/media/pages?new=true");
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        await RunningLinkivi.CaptureAsync(page, "page-html-telephone-modeles");
        await page.GotoAsync("/media/pages");
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        await cards.Filter(new() { HasText = "Visite" }).GetByRole(AriaRole.Link, new() { Name = "Ouvrir Visite" }).ClickAsync();
        await Assertions.Expect(code).ToHaveValueAsync(new Regex("Visite du site"));
        await RunningLinkivi.CaptureAsync(page, "page-html-telephone-code");
        await dialog.Locator(".html-view").GetByText("Aperçu").ClickAsync();
        await Assertions.Expect(preview.Locator("h1")).ToBeVisibleAsync();
        await page.WaitForTimeoutAsync(1000);
        await RunningLinkivi.CaptureAsync(page, "page-html-telephone-apercu");
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        await page.SetViewportSizeAsync(1440, 900);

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

        await Assertions.Expect(player.FrameLocator(".html-layer.visible iframe").Locator("h1")).ToHaveTextAsync("Visite du site", new() { Timeout = 15_000 });
        await Assertions.Expect(player.FrameLocator(".html-layer.visible iframe").Locator("h1")).ToBeVisibleAsync();
        await Assertions.Expect(player.Locator(".boot-screen")).ToHaveCountAsync(0, new() { Timeout = 15_000 });
        await player.WaitForTimeoutAsync(1500);
        await RunningLinkivi.CaptureAsync(player, "page-html-player");
        await Assertions.Expect(player.FrameLocator(".html-layer.visible iframe").Locator("h1[data-ready=oui]")).ToBeVisibleAsync(new() { Timeout = 30_000 });
        await RunningLinkivi.CaptureAsync(player, "page-html-player-importee");
        Assert.Equal("null", await player.FrameLocator(".html-layer.visible iframe").Locator("body").EvaluateAsync<string>("() => origin"));

        await page.GotoAsync($"/media/pages?new=true&model=blank&playlist={list.Split('/')[^1]}");
        await dialog.GetByRole(AriaRole.Tab, new() { Name = "JavaScript" }).ClickAsync();
        await dialog.GetByLabel("Code JavaScript").FillAsync("for (let i = 0; i < 1000; i++) clearInterval(i);");
        await Assertions.Expect(dialog.Locator("[data-state]")).ToContainTextAsync("La page ne répond plus.", new() { Timeout = 15_000 });
        await dialog.GetByLabel("Nom de la page").FillAsync("Arrêtée");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(row).ToHaveCountAsync(3);
        await page.GotoAsync("/screens");
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");
        for (var tries = 0; tries < 60; tries++)
        {
            await page.GotoAsync(list);
            if (await page.Locator("[data-html-blocked]").CountAsync() > 0)
            {
                break;
            }

            await page.WaitForTimeoutAsync(1000);
        }

        await Assertions.Expect(row.Nth(2)).ToContainTextAsync("Page bloquée");
        await Assertions.Expect(page.Locator("[data-html-blocked-screen]")).ToContainTextAsync("« Arrêtée » se bloque sur l’écran « Accueil 1 ».");
        await RunningLinkivi.CaptureAsync(page, "page-html-bloquee");
        await Assertions.Expect(player.Locator(".html-layer.visible")).ToHaveCountAsync(1, new() { Timeout = 15_000 });
    }

    private const string Logo = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 10 10' width='200' height='200'><circle cx='5' cy='5' r='5' fill='#14213d'/></svg>";

    private static byte[] Zip(params (string Name, string Content)[] files)
    {
        using var content = new MemoryStream();
        using (var zip = new ZipArchive(content, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, text) in files)
            {
                using var entry = zip.CreateEntry(name).Open();
                entry.Write(Encoding.UTF8.GetBytes(text));
            }
        }

        return content.ToArray();
    }
}
