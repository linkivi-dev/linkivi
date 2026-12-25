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

        var apps = page.Locator("#apps");
        var panel = (await apps.BoundingBoxAsync())!;
        var viewport = page.ViewportSize!;
        Assert.Equal((0, viewport.Height, viewport.Width), ((int)panel.Y, (int)panel.Height, (int)(panel.X + panel.Width)));
        await apps.GetByRole(AriaRole.Link, new() { Name = "Ajouter : Image" }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Heading)).ToHaveTextAsync("Choisir une image");
        await dialog.Locator(".tile", new() { HasText = "Façade" }).ClickAsync();
        await dialog.Locator(".tile", new() { HasText = "Hall" }).ClickAsync();
        await Assertions.Expect(dialog.Locator(".tile", new() { HasText = "Hall" }).Locator("input")).ToBeCheckedAsync();
        await Assertions.Expect(dialog.Locator(".tile", new() { HasText = "Façade" }).Locator("input")).Not.ToBeCheckedAsync();
        await Assertions.Expect(page.Locator("[data-picker-chosen]")).ToHaveTextAsync("Hall");
        var addButton = page.Locator("[data-picker-add]");
        await Assertions.Expect(addButton).ToHaveTextAsync("Ajouter cette image");
        await RunningLinkivi.CaptureAsync(page, "listes-ajouter");
        await addButton.ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Contenu ajouté.");
        var rows = page.Locator(".content-row");
        await Assertions.Expect(rows).ToHaveCountAsync(1);
        await apps.GetByRole(AriaRole.Link, new() { Name = "Ajouter : Image" }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Heading)).ToHaveTextAsync("Choisir une image");
        await ScriptsRunAsync(page);
        await dialog.Locator(".tile", new() { HasText = "Façade" }).DblClickAsync();
        await Assertions.Expect(rows).ToHaveCountAsync(2);
        await Assertions.Expect(rows.First).ToContainTextAsync("Hall");

        await page.GetByRole(AriaRole.Link, new() { Name = "Façade" }).ClickAsync();
        await dialog.GetByLabel("Durée").FillAsync("0:20");
        var stage = dialog.Locator("[data-look-stage]");
        await Assertions.Expect(stage.Locator("img.look-media")).ToHaveJSPropertyAsync("naturalWidth", 1920);
        await Assertions.Expect(stage).ToHaveAttributeAsync("data-fit", "whole");
        await dialog.GetByText("Remplir l'écran").ClickAsync();
        await Assertions.Expect(stage).ToHaveAttributeAsync("data-fit", "fill");
        var focus = dialog.Locator("[data-focus-pick]");
        await focus.ScrollIntoViewIfNeededAsync();
        var box = (await focus.BoundingBoxAsync())!;
        await page.Mouse.ClickAsync(box.X + (box.Width / 4), box.Y + (box.Height / 2));
        await Assertions.Expect(dialog.Locator("input[name=FocusX]")).ToHaveValueAsync("25");
        await dialog.GetByText("Zoom avant").ClickAsync();
        await Assertions.Expect(stage).ToHaveAttributeAsync("data-motion", "zoom-in");
        await dialog.GetByText("Période de diffusion").ClickAsync();
        await dialog.GetByLabel("Du", new() { Exact = true }).FillAsync("1.12.2026");
        await dialog.GetByLabel("Au (inclus)").FillAsync("31.12.2099");
        await dialog.GetByLabel("Nom dans la liste").FillAsync("Façade du siège");
        await RunningLinkivi.CaptureAsync(page, "listes-contenu");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Contenu enregistré.");
        await Assertions.Expect(rows.Nth(1)).ToContainTextAsync("Façade du siège");
        await Assertions.Expect(rows.Nth(1)).ToContainTextAsync("Remplir");
        await Assertions.Expect(rows.Nth(1)).ToContainTextAsync("Zoom avant");
        await Assertions.Expect(rows.Nth(1)).ToContainTextAsync("1.12.2026 – 31.12.2099");
        await Assertions.Expect(rows.Nth(1).Locator(".stepper-value")).ToHaveValueAsync("0:20");
        await Assertions.Expect(page.GetByText("2 contenus · boucle de 30 s")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".playlist-title .tag")).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Publier" })).ToHaveCountAsync(0);

        await ScriptsRunAsync(page);
        var grip = await page.GetByRole(AriaRole.Button, new() { Name = "Déplacer Façade" }).BoundingBoxAsync();
        var first = await rows.First.BoundingBoxAsync();
        await page.Mouse.MoveAsync(grip!.X + (grip.Width / 2), grip.Y + (grip.Height / 2));
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(grip.X + (grip.Width / 2), first!.Y + 4, new() { Steps = 8 });
        await Assertions.Expect(rows.First).ToHaveCSSAsync("transform", new Regex(@"^matrix\(1, 0, 0, 1, 0, [1-9]"));
        await RunningLinkivi.CaptureAsync(page, "listes-glisser");
        await page.Mouse.UpAsync();
        await Assertions.Expect(rows.First).ToContainTextAsync("Façade");
        await ScriptsRunAsync(page);

        var app = await apps.Locator(".app-item[data-app=\"image\"]").BoundingBoxAsync();
        var second = await rows.Nth(1).BoundingBoxAsync();
        await page.Mouse.MoveAsync(app!.X + 60, app.Y + (app.Height / 2));
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(app.X - 30, second!.Y + 4, new() { Steps = 4 });
        await Assertions.Expect(page.Locator(".carried")).ToHaveCountAsync(1);
        await page.WaitForTimeoutAsync(300);
        await Assertions.Expect(rows.Nth(1)).ToHaveCSSAsync("transform", "none");
        await page.Mouse.MoveAsync(second.X + 200, second.Y + 4, new() { Steps = 8 });
        await page.Mouse.MoveAsync(second.X + 200, second.Y + 6);
        await Assertions.Expect(rows.Nth(1)).ToHaveCSSAsync("transform", new Regex(@"^matrix\(1, 0, 0, 1, 0, [1-9]"));
        await Assertions.Expect(rows.First).ToHaveCSSAsync("transform", "none");
        var carried = page.Locator(".carried .new-row");
        await Assertions.Expect(carried).ToContainTextAsync("Nouvelle image");
        await Assertions.Expect(carried.Locator(".content-pos")).ToHaveTextAsync("2");
        await Assertions.Expect(rows.Nth(1).Locator(".content-pos")).ToHaveTextAsync("3");
        await RunningLinkivi.CaptureAsync(page, "listes-glisser-nouvelle-ligne");
        await page.Mouse.MoveAsync(second.X + 200, second.Y + 8);
        await page.Mouse.UpAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("add=image&at=2"));
        await Assertions.Expect(dialog).ToContainTextAsync("Ajoutée en position 2");
        await ScriptsRunAsync(page);
        await page.Locator("#picker-files").SetInputFilesAsync(new FilePayload { Name = "Parvis.jpg", MimeType = "image/jpeg", Buffer = MediaTests.Image(1920, 1080, SKColors.Goldenrod, SKEncodedImageFormat.Jpeg) });
        await Assertions.Expect(dialog.Locator(".tile", new() { HasText = "Parvis" }).Locator("input")).ToBeCheckedAsync();
        await addButton.ClickAsync();
        await Assertions.Expect(rows).ToHaveCountAsync(3);
        await Assertions.Expect(rows.Nth(1)).ToContainTextAsync("Parvis");
        await Assertions.Expect(rows.Nth(1)).ToHaveClassAsync(new Regex(@"\barrived\b"));
        await Assertions.Expect(rows.First).Not.ToHaveClassAsync(new Regex(@"\barrived\b"));
        await RunningLinkivi.CaptureAsync(page, "listes-liste");

        await page.Locator("a.back").ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Nouvelle liste" }).ClickAsync();
        await dialog.GetByLabel("Nom").FillAsync("Nouveautés");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();
        await page.Locator("a.back").ClickAsync();
        var cards = page.Locator(".playlist-card");
        await Assertions.Expect(cards).ToHaveCountAsync(2);
        await Assertions.Expect(cards.First).ToContainTextAsync("Nouveautés");
        await Assertions.Expect(cards.Nth(1)).ToContainTextAsync("3 contenus · boucle de 40 s");
        await Assertions.Expect(cards.Nth(1).Locator(".usage-tag")).ToHaveTextAsync("Sur aucun écran");
        await Assertions.Expect(cards.Nth(1).Locator(".mosaic img")).ToHaveCountAsync(3);
        await RunningLinkivi.CaptureAsync(page, "listes");

        await cards.First.ClickAsync();
        await page.Locator(".playlist-head .row-menu summary").ClickAsync();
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
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        await RunningLinkivi.CaptureAsync(page, "listes-telephone");
    }

    /// <summary>
    /// After a page came back from the server, waits until its scripts ran: the rows dragged or the tiles double-clicked do nothing before
    /// (playlists.js is deferred, so it runs before « DOMContentLoaded »). Its text shows earlier, which is why the page being there is not enough.
    /// </summary>
    private static Task ScriptsRunAsync(IPage page) => page.WaitForLoadStateAsync(LoadState.DOMContentLoaded);

    internal static async Task ImportAsync(IPage page, params (string Name, SKColor Color)[] images)
    {
        await page.GotoAsync("/media?import=true");
        await page.GetByRole(AriaRole.Dialog).GetByLabel("Choisir des fichiers").SetInputFilesAsync(images.Select(i =>
            new FilePayload { Name = i.Name, MimeType = "image/jpeg", Buffer = MediaTests.Image(1920, 1080, i.Color, SKEncodedImageFormat.Jpeg) }));
        await page.GetByRole(AriaRole.Button, new() { Name = "Importer" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex(@"/media\?(done=Imported&)?n=\d"));
        await Assertions.Expect(page.Locator(".media-card", new() { HasText = Path.GetFileNameWithoutExtension(images[^1].Name) })).ToHaveCountAsync(1);
    }
}
