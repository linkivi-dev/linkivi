using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>
/// What the web player does with the settings of an Image content (applications.md, rules 5, 6 and 8): an image set to
/// fill the screen with a slow zoom, and an image out of its period skipped in the loop.
/// </summary>
[Trait("Category", "E2E")]
public class ImageLookTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task The_player_fills_the_screen_zooms_and_skips_a_content_out_of_its_period()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await PlaylistTests.ImportAsync(page, ("Façade.jpg", SKColors.SteelBlue), ("Hall.jpg", SKColors.DarkOrange));
        await page.GotoAsync("/playlists?new=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Nom").FillAsync("Accueil");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();
        var rows = page.Locator(".content-row");
        foreach (var name in new[] { "Façade", "Hall" })
        {
            await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter : Image" }).ClickAsync();
            await dialog.Locator(".tile", new() { HasText = name }).DblClickAsync();
            await Assertions.Expect(rows.Last).ToContainTextAsync(name);
        }

        await page.GetByRole(AriaRole.Link, new() { Name = "Façade" }).ClickAsync();
        await dialog.GetByLabel("Durée").FillAsync("0:04");
        await dialog.GetByText("Remplir l'écran").ClickAsync();
        await dialog.GetByText("Zoom avant").ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Contenu enregistré.");
        await page.GetByRole(AriaRole.Link, new() { Name = "Hall" }).ClickAsync();
        await dialog.GetByText("Période de diffusion").ClickAsync();
        await dialog.GetByLabel("Du", new() { Exact = true }).FillAsync("1.1.2020");
        await dialog.GetByLabel("Au (inclus)").FillAsync("31.1.2020");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(rows.Last).ToContainTextAsync("1.1.2020 – 31.1.2020");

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

        var shown = player.Locator("img.layer.visible");
        await Assertions.Expect(shown).ToHaveClassAsync(new Regex(@"\bzoom-in\b"));
        await Assertions.Expect(shown).ToHaveCSSAsync("object-fit", "cover");
        await Assertions.Expect(player.Locator(".backdrop.visible")).ToHaveCountAsync(0);
        var source = await shown.GetAttributeAsync("src");
        await player.WaitForTimeoutAsync(2500);
        await RunningLinkivi.CaptureAsync(player, "player-remplir-zoom");
        await player.WaitForTimeoutAsync(3500);
        await Assertions.Expect(player.Locator("img.layer.visible")).ToHaveAttributeAsync("src", source!);
        await Assertions.Expect(player.Locator("img.layer.visible")).ToHaveClassAsync(new Regex(@"\bzoom-in\b"));
    }
}
