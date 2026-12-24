using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>« Retourner l'image » and the preview of the playlist in the window of a screen (ecrans.md, rules 9 bis and 16 bis; players.md, rule 16 bis).</summary>
[Trait("Category", "E2E")]
public class ScreenMirrorTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task A_screen_shows_its_playlist_in_the_preview_and_flips_its_picture_once_published()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await PlaylistTests.ImportAsync(page, ("Façade.jpg", SKColors.SteelBlue));
        await ScreenTests.CreatePlaylistAsync(page, "Bienvenue");
        var player = await linkivi.NewPageAsync("fr-CH");
        await player.SetViewportSizeAsync(1280, 720);
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await page.GotoAsync("/screens?connect=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync("Hall 1");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Hall 1", Exact = true }).ClickAsync();
        await AccountJourneys.ChooseAsync(dialog, "Liste diffusée", "Bienvenue");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Hall 1", Exact = true }).ClickAsync();
        await Assertions.Expect(dialog.Locator(".screen-slide.is-on img.fit")).ToHaveJSPropertyAsync("naturalWidth", 1920);

        var stage = dialog.Locator(".screen-stage:visible");
        await Assertions.Expect(stage).ToHaveCSSAsync("transform", "none");
        await dialog.GetByTitle("Tête en bas").ClickAsync();
        await Assertions.Expect(dialog.Locator("input[data-mirror=MirrorY]")).ToBeCheckedAsync();
        await Assertions.Expect(stage).ToHaveCSSAsync("transform", "matrix(1, 0, 0, -1, 0, 0)");
        await RunningLinkivi.CaptureAsync(page, "ecrans-retourner");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("L'écran a été enregistré. Cliquez sur « Publier » pour l'envoyer à l'écran.");
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");

        await Assertions.Expect(player.Locator(".stage")).ToHaveClassAsync(new Regex(@"\bmirror-y\b"));
        await Assertions.Expect(player.Locator(".stage")).ToHaveCSSAsync("transform", "matrix(1, 0, 0, -1, 0, 0)");
        await Assertions.Expect(player.Locator(".layer.visible")).ToHaveJSPropertyAsync("naturalWidth", 1920);
        await RunningLinkivi.CaptureAsync(player, "player-retourne");
    }
}
