using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>Parcours of the Diaporama images application (applications.md, rules 33 to 43): choose several images, set the slideshow, see it play in the player.</summary>
[Trait("Category", "E2E")]
public class SlideshowTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task Images_chosen_in_order_become_a_slideshow_that_the_player_plays_one_after_the_other()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await PlaylistTests.ImportAsync(page, ("Façade.jpg", SKColors.SteelBlue), ("Hall.jpg", SKColors.DarkOrange), ("Salle.jpg", SKColors.SeaGreen));
        await page.GotoAsync("/playlists?new=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Nom").FillAsync("Accueil");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter : Diaporama d’images" }).ClickAsync();
        foreach (var name in new[] { "Salle", "Façade", "Hall" })
        {
            await dialog.Locator(".tile", new() { HasText = name }).ClickAsync();
        }

        await Assertions.Expect(dialog.Locator(".tile", new() { HasText = "Salle" }).Locator(".check")).ToHaveAttributeAsync("data-n", "1");
        await Assertions.Expect(dialog.Locator(".picker-foot-note")).ToContainTextAsync("3 sélectionnées");
        await RunningLinkivi.CaptureAsync(page, "diaporama-choix");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer le diaporama" }).ClickAsync();
        var row = page.Locator(".content-row");
        await Assertions.Expect(row).ToContainTextAsync("3 images");

        await row.GetByRole(AriaRole.Link).First.ClickAsync();
        var slides = dialog.Locator(".slide");
        await Assertions.Expect(slides).ToHaveCountAsync(3);
        await Assertions.Expect(slides.First).ToContainTextAsync("Salle");
        await slides.First.GetByRole(AriaRole.Button, new() { Name = "Reculer Salle" }).ClickAsync();
        await Assertions.Expect(slides.First).ToContainTextAsync("Façade");
        await dialog.GetByLabel("Durée par image").FillAsync("0:03");
        await dialog.GetByText("Glisser", new() { Exact = true }).ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-total]")).ToHaveTextAsync("0:09");
        await RunningLinkivi.CaptureAsync(page, "diaporama-fenetre");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Contenu enregistré.");
        await Assertions.Expect(row).ToContainTextAsync("3 s chacune");

        var player = await linkivi.NewPageAsync("fr-CH");
        await player.SetViewportSizeAsync(1280, 720);
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await page.GotoAsync("/screens?connect=true");
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await dialog.GetByLabel("Nom").FillAsync("Accueil 1");
        await AccountJourneys.ChooseAsync(dialog, "Liste diffusée", "Accueil");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();

        var shown = player.Locator("img.layer.visible");
        await Assertions.Expect(shown).ToHaveCountAsync(1);
        var first = await shown.GetAttributeAsync("src");
        await Assertions.Expect(player.Locator("img.layer.visible")).Not.ToHaveAttributeAsync("src", first!, new() { Timeout = 10_000 });
        await RunningLinkivi.CaptureAsync(player, "diaporama-player");
    }

    [Fact]
    public async Task Videos_chosen_in_order_become_a_slideshow_with_an_extract_for_each()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await page.GotoAsync("/media?import=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Choisir des fichiers").SetInputFilesAsync(
        [
            new FilePayload { Name = "Visite.mp4", MimeType = "video/mp4", Buffer = VideoTests.FakeVideo("duration=20") },
            new FilePayload { Name = "Hall.mp4", MimeType = "video/mp4", Buffer = VideoTests.FakeVideo("duration=30") },
        ]);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Importer" }).ClickAsync();
        await Assertions.Expect(page.Locator(".media-card", new() { HasText = "Visite" })).ToContainTextAsync("0:20 · ", new() { Timeout = 20_000 });
        await Assertions.Expect(page.Locator(".media-card", new() { HasText = "Hall" })).ToContainTextAsync("0:30 · ", new() { Timeout = 20_000 });
        await page.GotoAsync("/playlists?new=true");
        await dialog.GetByLabel("Nom").FillAsync("Accueil");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter : Diaporama de vidéos" }).ClickAsync();
        await dialog.Locator(".tile", new() { HasText = "Hall" }).ClickAsync();
        await dialog.Locator(".tile", new() { HasText = "Visite" }).ClickAsync();
        await Assertions.Expect(dialog.Locator(".picker-foot-note")).ToContainTextAsync("2 sélectionnées · 0:50");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer le diaporama" }).ClickAsync();
        var row = page.Locator(".content-row");
        await Assertions.Expect(row).ToContainTextAsync("2 vidéos");
        await Assertions.Expect(row).ToContainTextAsync("0:50");

        await row.GetByRole(AriaRole.Link).First.ClickAsync();
        var slides = dialog.Locator(".slide");
        await Assertions.Expect(slides.First).ToContainTextAsync("Hall");
        await slides.Last.GetByLabel("Début").FillAsync("0:05");
        await slides.Last.GetByLabel("Fin").FillAsync("0:15");
        await dialog.GetByText("Fondu au noir", new() { Exact = true }).ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-total]")).ToHaveTextAsync("0:40");
        await RunningLinkivi.CaptureAsync(page, "diaporama-videos-fenetre");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Contenu enregistré.");
        await Assertions.Expect(row).ToContainTextAsync("0:40");
        await Assertions.Expect(row).ToContainTextAsync("Fondu au noir");
    }
}
