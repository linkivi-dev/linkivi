using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>Widgets (applications.md, rules 19 to 29; ecrans.md, rule 49; players.md, rule 19), with the web player in a browser of its own.</summary>
[Trait("Category", "E2E")]
public class WidgetTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task Widgets_turned_on_in_Reglages_are_placed_on_a_screen_by_dragging_and_reach_it_at_Publier()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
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
        await dialog.GetByLabel("Nom").FillAsync("Accueil 1");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("est connecté");
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();
        await Assertions.Expect(dialog).ToContainTextAsync("Aucun widget activé");
        await AccountJourneys.ChooseAsync(dialog, "Liste diffusée", "Bienvenue");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");
        await Assertions.Expect(player.Locator(".layer.visible")).ToHaveJSPropertyAsync("naturalWidth", 1920);

        await page.GotoAsync("/settings/widgets");
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Ajouter un widget" })).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator("[data-group=on] .widget-rows-empty")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-group=off] .app-row")).ToHaveCountAsync(6);
        await page.GetByRole(AriaRole.Switch, new() { Name = "« Date et heure » pour l’entreprise" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("« Date et heure » est activé.");
        await Assertions.Expect(page.Locator("[data-group=on] .app-row[data-kind=Clock]")).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Switch, new() { Name = "« Texte défilant » pour l’entreprise" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Switch, new() { Name = "« Texte défilant » pour l’entreprise" })).ToHaveAttributeAsync("aria-checked", "true");
        await RunningLinkivi.CaptureAsync(page, "widgets-liste");

        await page.GotoAsync("/screens");
        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();
        await dialog.Locator("label[for=screen-tab-widgets]").ClickAsync();
        var clockItem = dialog.Locator(".wg-item[data-kind=Clock]");
        await Assertions.Expect(dialog.GetByRole(AriaRole.Switch, new() { Name = "« Date et heure » sur cet écran" })).Not.ToBeCheckedAsync();
        await clockItem.Locator("label.switch").ClickAsync();
        var clock = dialog.Locator(".wd-layer > [data-wd=clock]");
        await Assertions.Expect(clock).ToHaveClassAsync(new Regex(@"\bwd-bottom-right\b"));
        await Assertions.Expect(clock.Locator(".wd-time")).ToHaveTextAsync(new Regex(@"^\d{2}:\d{2}$"));
        await Assertions.Expect(dialog.Locator("[data-bar=Clock]")).ToBeVisibleAsync();
        await dialog.Locator("[data-bar=Clock] label.seg-opt", new() { HasTextRegex = new Regex("^L$") }).ClickAsync();
        await Assertions.Expect(clock).ToHaveClassAsync(new Regex(@"\bwd-large\b"));

        await dialog.Locator(".wg-item[data-kind=Ticker] label.switch").ClickAsync();
        await dialog.GetByLabel("Texte", new() { Exact = true }).FillAsync("Bienvenue chez Horizon SA\n\nRéunion d'équipe à 14 h");
        await dialog.GetByLabel("Étiquette").FillAsync("Infos");
        await Assertions.Expect(dialog.Locator(".wd-layer > .wd-band-bottom .wd-label")).ToHaveTextAsync("Infos");
        await Assertions.Expect(dialog.Locator(".wd-layer > .wd-band-bottom .wd-run")).ToContainTextAsync("Bienvenue chez Horizon SA   •   Réunion d'équipe à 14 h");
        await dialog.Locator(".wg-item[data-kind=Clock] .wg-name").ClickAsync();
        var taken = dialog.Locator("[data-slots=Clock] .wd-slot[data-place=BandBottom]");
        await Assertions.Expect(taken).ToHaveClassAsync(new Regex(@"\bis-taken\b"));
        await Assertions.Expect(taken.Locator(".wd-slot-ban")).ToBeVisibleAsync();
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await RunningLinkivi.CaptureAsync(page, "ecran-widgets");
        await clock.DragToAsync(dialog.Locator("[data-slots=Clock] .wd-slot[data-place=BandTop]"));
        await Assertions.Expect(clock).ToHaveClassAsync(new Regex(@"\bwd-band-top\b"));
        var align = dialog.Locator("[data-bar=Clock] .wd-bar-align");
        await Assertions.Expect(dialog.Locator("[data-bar=Clock] .wd-bar-size")).ToBeHiddenAsync();
        await align.GetByText("Centre", new() { Exact = true }).ClickAsync();
        await Assertions.Expect(clock).ToHaveClassAsync(new Regex(@"\bwd-align-center\b"));
        await RunningLinkivi.CaptureAsync(page, "ecran-widgets-bandeau");
        await clock.DragToAsync(dialog.Locator("[data-slots=Clock] .wd-slot[data-place=TopLeft]"));
        await Assertions.Expect(clock).ToHaveClassAsync(new Regex(@"\bwd-top-left\b"));
        await Assertions.Expect(clockItem.Locator("[data-wg-place]")).ToHaveTextAsync("En haut à gauche");
        await RunningLinkivi.CaptureAsync(page, "ecran-widgets-glisse");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page.Locator(".screen-pending")).ToHaveTextAsync("À publier");
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");
        await Assertions.Expect(player.Locator(".widgets .wd-top-left .wd-time")).ToHaveTextAsync(new Regex(@"^\d{2}:\d{2}$"));
        await Assertions.Expect(player.Locator(".widgets .wd-top-left")).ToHaveClassAsync(new Regex(@"\bwd-large\b"));
        await Assertions.Expect(player.Locator(".widgets .wd-band-bottom .wd-label")).ToHaveTextAsync("Infos");
        await Assertions.Expect(player.Locator(".stage")).ToHaveClassAsync(new Regex(@"\bband-bottom\b"));
        await Assertions.Expect(player.Locator(".layer.visible")).ToHaveCSSAsync("bottom", new Regex(@"^[1-9]"));
        var heights = await player.EvaluateAsync<double[]>(
            "() => ['.layer.visible', '.stage', '.wd-band-bottom'].map(s => document.querySelector(s).getBoundingClientRect().height)");
        Assert.Equal(heights[1] - heights[2], heights[0], 0.5);
        await player.WaitForTimeoutAsync(1500);
        await RunningLinkivi.CaptureAsync(player, "player-widgets");

        await page.GotoAsync("/settings/widgets");
        await Assertions.Expect(page.Locator(".widget-rows .app-row").First).ToContainTextAsync("Sur 1 écran sur 1");
        await page.GetByRole(AriaRole.Switch, new() { Name = "« Texte défilant » pour l’entreprise" }).ClickAsync();
        await Assertions.Expect(dialog).ToContainTextAsync("Il est sur 1 écran : Accueil 1.");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Couper" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("« Texte défilant » est coupé.");
        await page.GotoAsync("/screens");
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");
        await Assertions.Expect(player.Locator(".widgets .wd-band")).ToHaveCountAsync(0);
        await Assertions.Expect(player.Locator(".widgets .wd-corner")).ToHaveCountAsync(1);

        await page.SetViewportSizeAsync(375, 760);
        await page.GotoAsync("/settings/widgets");
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        await RunningLinkivi.CaptureAsync(page, "widgets-liste-telephone");
        await page.GotoAsync("/screens");
        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();
        await dialog.Locator("label[for=screen-tab-widgets]").ClickAsync();
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        await RunningLinkivi.CaptureAsync(page, "ecran-widgets-telephone");
    }
}
