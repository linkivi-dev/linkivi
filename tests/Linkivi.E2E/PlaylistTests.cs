using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

[Trait("Category", "E2E")]
public class PlaylistTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task P1_to_P3_an_editor_builds_publishes_changes_and_deletes_playlists()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await ImportAsync(page, ("Façade.jpg", SKColors.SteelBlue), ("Hall.jpg", SKColors.DarkOrange), ("Équipe 2026.jpg", SKColors.SeaGreen));

        await page.GetByRole(AriaRole.Navigation, new() { Name = "Menu principal" }).GetByRole(AriaRole.Link, new() { Name = "Listes" }).ClickAsync();
        await Assertions.Expect(page.GetByText("Aucune liste pour l'instant")).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Nouvelle liste" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Nom").FillAsync("Bienvenue");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Bienvenue");
        await Assertions.Expect(page.GetByText("Cette liste est vide")).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText("Ajoutez au moins un contenu.")).ToBeVisibleAsync();

        var apps = page.Locator("#apps");
        await apps.GetByRole(AriaRole.Link, new() { Name = "Ajouter : Image" }).ClickAsync();
        await dialog.Locator(".tile", new() { HasText = "Hall" }).ClickAsync();
        await dialog.Locator(".tile", new() { HasText = "Façade" }).ClickAsync();
        await Assertions.Expect(dialog.Locator(".tile", new() { HasText = "Hall" }).Locator(".order")).ToHaveTextAsync("1");
        await Assertions.Expect(dialog.Locator(".tile", new() { HasText = "Façade" }).Locator(".order")).ToHaveTextAsync("2");
        var addButton = page.Locator("[data-picker-add]");
        await Assertions.Expect(addButton).ToHaveTextAsync("Ajouter 2 images");
        await RunningLinkivi.CaptureAsync(page, "listes-ajouter");
        await addButton.ClickAsync();
        var rows = page.Locator(".content-row");
        await Assertions.Expect(rows).ToHaveCountAsync(2);
        await Assertions.Expect(rows.First).ToContainTextAsync("Hall");

        await page.GetByRole(AriaRole.Link, new() { Name = "Façade" }).ClickAsync();
        await dialog.GetByLabel("Durée").FillAsync("0:20");
        await Assertions.Expect(dialog.Locator(".preview-stage img")).ToHaveJSPropertyAsync("naturalWidth", 1920);
        await RunningLinkivi.CaptureAsync(page, "listes-contenu");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(rows.Nth(1)).ToContainTextAsync("0:20");
        await Assertions.Expect(page.GetByText("2 contenus · boucle de 30 s")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".playlist-title .tag")).ToHaveTextAsync("Jamais publiée");

        await page.GetByRole(AriaRole.Button, new() { Name = "Publier" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("Publiée. Aucun écran ne diffuse encore cette liste.");
        await Assertions.Expect(page.Locator(".playlist-title .tag")).ToHaveTextAsync("Publiée");
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Publier" })).ToBeDisabledAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Déplacer Façade" }).DragToAsync(rows.First, new() { TargetPosition = new() { X = 40, Y = 4 } });
        await Assertions.Expect(rows.First).ToContainTextAsync("Façade");
        await Assertions.Expect(page.Locator(".playlist-title .tag")).ToHaveTextAsync("Modifications à publier");

        await apps.Locator(".app-item", new() { HasText = "Image" }).DragToAsync(rows.Nth(1), new() { TargetPosition = new() { X = 200, Y = 4 } });
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("add=image&at=2"));
        await Assertions.Expect(dialog).ToContainTextAsync("Ajoutées en position 2");
        await page.Locator("#picker-files").SetInputFilesAsync(new FilePayload { Name = "Parvis.jpg", MimeType = "image/jpeg", Buffer = MediaTests.Image(1920, 1080, SKColors.Goldenrod, SKEncodedImageFormat.Jpeg) });
        await Assertions.Expect(dialog.Locator(".tile", new() { HasText = "Parvis" }).Locator(".order")).ToHaveTextAsync("1");
        await addButton.ClickAsync();
        await Assertions.Expect(rows).ToHaveCountAsync(3);
        await Assertions.Expect(rows.Nth(1)).ToContainTextAsync("Parvis");
        await RunningLinkivi.CaptureAsync(page, "listes-liste");
        await page.GetByRole(AriaRole.Button, new() { Name = "Publier" }).ClickAsync();
        await Assertions.Expect(page.Locator(".playlist-title .tag")).ToHaveTextAsync("Publiée");

        await page.Locator("a.back").ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Nouvelle liste" }).ClickAsync();
        await dialog.GetByLabel("Nom").FillAsync("Nouveautés");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();
        await page.Locator("a.back").ClickAsync();
        var cards = page.Locator(".playlist-card");
        await Assertions.Expect(cards).ToHaveCountAsync(2);
        await Assertions.Expect(cards.First).ToContainTextAsync("3 contenus · boucle de 40 s · aucun écran");
        await Assertions.Expect(cards.First.Locator(".mosaic img")).ToHaveCountAsync(3);
        await RunningLinkivi.CaptureAsync(page, "listes");

        await cards.Nth(1).ClickAsync();
        await page.Locator(".publish-box summary").ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Supprimer la liste" }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Heading)).ToHaveTextAsync("Supprimer « Nouveautés » ?");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Supprimer" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("La liste a été supprimée.");
        await Assertions.Expect(cards).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task On_a_phone_a_playlist_fits_the_screen_with_publish_across_it()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(375, 760);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await ImportAsync(page, ("Photo d'équipe très longue pour le téléphone.jpg", SKColors.SteelBlue));
        await page.GotoAsync("/playlists?new=true");
        await page.GetByRole(AriaRole.Dialog).GetByLabel("Nom").FillAsync("Bienvenue au siège");
        await page.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter : Image" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog).Locator(".tile").First.ClickAsync();
        await page.Locator("[data-picker-add]").ClickAsync();

        await Assertions.Expect(page.Locator(".content-row")).ToHaveCountAsync(1);
        var width = await page.EvaluateAsync<int>("document.documentElement.scrollWidth");
        Assert.True(width <= 375, $"The page is {width} px wide.");
        await RunningLinkivi.CaptureAsync(page, "listes-telephone");
    }

    internal static async Task ImportAsync(IPage page, params (string Name, SKColor Color)[] images)
    {
        await page.GotoAsync("/media?import=true");
        await page.GetByRole(AriaRole.Dialog).GetByLabel("Choisir des images").SetInputFilesAsync(images.Select(i =>
            new FilePayload { Name = i.Name, MimeType = "image/jpeg", Buffer = MediaTests.Image(1920, 1080, i.Color, SKEncodedImageFormat.Jpeg) }));
        await page.GetByRole(AriaRole.Button, new() { Name = "Importer" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/media"));
        await Assertions.Expect(page.Locator(".media-card")).ToHaveCountAsync(images.Length);
    }
}
