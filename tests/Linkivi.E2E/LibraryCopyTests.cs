using Linkivi.Immich;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>
/// « Copier dans la médiathèque » followed without reloading (medias.md, rule 26; maquette medias-copie-en-cours.html): in the viewer, then at
/// the bottom right of every page and on its card of the library, to its end or to « Annuler ».
/// </summary>
[Trait("Category", "E2E")]
[Collection(IntegrationJourneys.Collection)]
public class LibraryCopyTests(RunningLinkivi linkivi)
{
    private const string Album = "/media/immich?album=00000001-0000-4000-8000-0000ffffffff";

    [Fact]
    public async Task A_copy_is_followed_from_the_viewer_to_the_library_and_another_is_cancelled()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await page.GotoAsync("/settings/apps?add=true&app=Immich");
        await page.GetByRole(AriaRole.Dialog).Locator(".store-page-head").GetByRole(AriaRole.Button, new() { Name = "Installer" }).ClickAsync();
        var connect = page.GetByRole(AriaRole.Dialog, new() { Name = "Connecter votre serveur Immich" });
        await connect.GetByLabel("Adresse du serveur").FillAsync("https://photos.horizon-sa.ch");
        await connect.GetByLabel("Clé d’API").FillAsync("cle-de-demonstration");
        await connect.GetByRole(AriaRole.Button, new() { Name = "Connecter", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status).First).ToContainTextAsync("Serveur Immich connecté");
        var immich = linkivi.Services.GetRequiredService<FakeImmichServer>();
        immich.Holds = true;
        try
        {
            var viewer = page.GetByRole(AriaRole.Dialog);
            var box = viewer.Locator(".canva-copy");
            var tray = page.Locator(".copy-tray");
            await page.GotoAsync($"{Album}&open=00000001-0000-4000-8000-000000000000");
            await RunningLinkivi.CaptureAsync(page, "copie-avant");
            await box.GetByRole(AriaRole.Button, new() { Name = "Copier la photo" }).ClickAsync();
            await Assertions.Expect(box).ToContainTextAsync("Copie…");
            await Assertions.Expect(box.Locator("[data-copy-percent]")).ToHaveTextAsync(new System.Text.RegularExpressions.Regex("^(49|50) %$"));
            await RunningLinkivi.CaptureAsync(page, "copie-visionneuse");

            await viewer.GetByRole(AriaRole.Link, new() { Name = "Fermer" }).ClickAsync();
            await Assertions.Expect(page.Locator("[data-immich-item] .copy-badge")).ToHaveTextAsync("Copie en cours");
            await Assertions.Expect(tray).ToContainTextAsync("1 copie en cours");
            await RunningLinkivi.CaptureAsync(page, "copie-onglet");
            await page.GotoAsync("/playlists");
            await tray.Locator("summary").ClickAsync();
            await Assertions.Expect(tray.Locator("li")).ToBeHiddenAsync();
            await page.ReloadAsync();
            await Assertions.Expect(tray.Locator("li")).ToBeHiddenAsync();
            await tray.Locator("summary").ClickAsync();
            await Assertions.Expect(tray.Locator("li")).ToBeVisibleAsync();
            await RunningLinkivi.CaptureAsync(page, "copie-suivi");

            await page.GotoAsync("/media");
            await Assertions.Expect(page.Locator("[data-copy-card]")).ToContainTextAsync("IMG_1000.jpg");
            await RunningLinkivi.CaptureAsync(page, "copie-mediatheque");
            await page.SetViewportSizeAsync(375, 812);
            await RunningLinkivi.AssertFitsAPhoneAsync(page);
            await RunningLinkivi.CaptureAsync(page, "copie-mediatheque-telephone");
            await page.SetViewportSizeAsync(1440, 900);

            // A second copy, stopped from the panel, leaves nothing.
            await page.GotoAsync($"{Album}&open=00000001-0000-4000-8000-000000000001");
            await box.GetByRole(AriaRole.Button, new() { Name = "Copier la photo" }).ClickAsync();
            await box.GetByRole(AriaRole.Button, new() { Name = "Annuler" }).ClickAsync();
            await Assertions.Expect(box.GetByRole(AriaRole.Button, new() { Name = "Copier la photo" })).ToBeVisibleAsync();

            // The end arrives by itself, in the panel then in the viewer.
            await page.GotoAsync("/playlists");
            await page.EvaluateAsync("window.untouched = true");
            immich.Holds = false;
            await Assertions.Expect(tray).ToContainTextAsync("Copie terminée");
            Assert.True(await page.EvaluateAsync<bool>("window.untouched === true"), "The page was loaded again.");
            await RunningLinkivi.CaptureAsync(page, "copie-terminee");
            await tray.GetByRole(AriaRole.Link, new() { Name = "Voir IMG_1000.jpg dans la médiathèque" }).ClickAsync();
            await Assertions.Expect(viewer.GetByRole(AriaRole.Heading).First).ToContainTextAsync("IMG_1000");
            await Assertions.Expect(tray).ToHaveCountAsync(0);

            immich.Cuts = true;
            await page.GotoAsync($"{Album}&open=00000001-0000-4000-8000-000000000002");
            await box.GetByRole(AriaRole.Button, new() { Name = "Copier la photo" }).ClickAsync();
            await Assertions.Expect(box).ToContainTextAsync("Immich ne répond plus. Rien n’a été copié.");
            await RunningLinkivi.CaptureAsync(page, "copie-impossible");
            await viewer.GetByRole(AriaRole.Link, new() { Name = "Fermer" }).ClickAsync();
            await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
            await RunningLinkivi.CaptureAsync(page, "copie-impossible-suivi-sombre");
            await tray.GetByRole(AriaRole.Button, new() { Name = "Fermer le suivi" }).ClickAsync();
            await Assertions.Expect(tray).ToHaveCountAsync(0);
            await page.GotoAsync($"{Album}&open=00000001-0000-4000-8000-000000000000");
            await Assertions.Expect(box).ToContainTextAsync("Dans la médiathèque");
            await RunningLinkivi.CaptureAsync(page, "copie-deja-faite-sombre");
        }
        finally
        {
            (immich.Holds, immich.Cuts) = (false, false);
        }
    }
}
