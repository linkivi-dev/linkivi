using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>Widgets (applications.md, rules 19 to 31; ecrans.md, rule 49; players.md, rule 19), with the web player in a browser of its own.</summary>
[Trait("Category", "E2E")]
public class WidgetTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task A_clock_and_a_scrolling_text_reach_the_screen_at_Publier_and_one_is_cut_on_that_screen()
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
        await dialog.GetByLabel("Nom").FillAsync("Accueil 1");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("est connecté");
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();
        await Assertions.Expect(dialog).ToContainTextAsync("Aucun widget sur cet écran.");
        await AccountJourneys.ChooseAsync(dialog, "Liste diffusée", "Bienvenue");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");
        await Assertions.Expect(player.Locator(".layer.visible")).ToHaveJSPropertyAsync("naturalWidth", 1920);

        await page.GotoAsync("/settings/widgets");
        await Assertions.Expect(page.GetByText("Aucun widget pour l’instant")).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter un widget" }).First.ClickAsync();
        await Assertions.Expect(dialog.Locator(".cat-tile.is-soon")).ToHaveCountAsync(5);
        await Assertions.Expect(dialog.Locator(".store-card.is-ready .store-status")).ToHaveTextAsync(["Disponible", "Disponible", "Disponible"]);
        await Assertions.Expect(dialog.Locator(".store-card.is-ready .wd-stage .wd-time")).ToHaveTextAsync(new Regex(@"^\d{2}:\d{2}$"));
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await RunningLinkivi.CaptureAsync(page, "widgets-store");
        await dialog.Locator(".store-main").EvaluateAsync("main => main.scrollTop = main.scrollHeight");
        await RunningLinkivi.CaptureAsync(page, "widgets-store-bas");
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Messages" }).ClickAsync();
        await Assertions.Expect(dialog.Locator(".store-card")).ToHaveCountAsync(2);
        await page.Locator("[data-app-filter]").FillAsync("horloge murale");
        await Assertions.Expect(page.Locator("[data-store-empty]")).ToBeVisibleAsync();
        await page.GotoAsync("/settings/widgets?add=true");
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Ajouter « Date et heure »" }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Heading)).ToHaveTextAsync("Nouveau widget · Date et heure");
        var edited = dialog.Locator(".wd-stage:not([hidden]) [data-edited]");
        await Assertions.Expect(edited).ToHaveClassAsync(new Regex(@"\bwd-bottom-right\b"));
        await Assertions.Expect(edited.Locator(".wd-time")).ToHaveTextAsync(new Regex(@"^\d{2}:\d{2}$"));
        await dialog.GetByText("Grand", new() { Exact = true }).ClickAsync();
        await dialog.GetByText("À aiguilles", new() { Exact = true }).ClickAsync();
        await Assertions.Expect(edited).ToHaveClassAsync(new Regex(@"\bwd-large\b"));
        await Assertions.Expect(edited.Locator(".wd-dial")).ToBeVisibleAsync();
        await dialog.GetByText("Numérique", new() { Exact = true }).ClickAsync();
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await RunningLinkivi.CaptureAsync(page, "widgets-horloge");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Ajouter", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("« Date et heure » est ajouté. Cliquez sur « Publier » dans Écrans pour l’envoyer.");

        await page.GotoAsync("/settings/widgets?new=ticker");
        await Assertions.Expect(dialog.Locator("input[name='Input.Place'][value=BottomRight]")).ToBeDisabledAsync();
        await Assertions.Expect(dialog.Locator("input[name='Input.Place'][value=BandBottom]")).ToBeCheckedAsync();
        await dialog.GetByLabel("Texte", new() { Exact = true }).FillAsync("Bienvenue chez Horizon SA\n\nRéunion d'équipe à 14 h");
        await dialog.GetByLabel("Étiquette").FillAsync("Infos");
        await Assertions.Expect(edited.Locator(".wd-label")).ToHaveTextAsync("Infos");
        await Assertions.Expect(edited.Locator(".wd-run")).ToContainTextAsync("Bienvenue chez Horizon SA   •   Réunion d'équipe à 14 h");
        await Assertions.Expect(dialog.Locator(".wd-stage:not([hidden]) .wd-content")).ToHaveCSSAsync("bottom", new Regex(@"^[1-9]"));
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await RunningLinkivi.CaptureAsync(page, "widgets-texte-defilant");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Ajouter", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("« Texte défilant » est ajouté.");
        await Assertions.Expect(page.Locator(".widget-rows .app-row")).ToHaveCountAsync(2);
        await Assertions.Expect(page.Locator(".widget-rows .app-row").First).ToContainTextAsync("Date et heure · numérique, avec la date");
        await RunningLinkivi.CaptureAsync(page, "widgets-liste");

        await page.GotoAsync("/screens");
        await Assertions.Expect(page.Locator(".screen-pending")).ToHaveTextAsync("À publier");
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");
        await Assertions.Expect(player.Locator(".widgets .wd-bottom-right .wd-time")).ToHaveTextAsync(new Regex(@"^\d{2}:\d{2}$"));
        await Assertions.Expect(player.Locator(".widgets .wd-band-bottom .wd-label")).ToHaveTextAsync("Infos");
        await Assertions.Expect(player.Locator(".stage")).ToHaveClassAsync(new Regex(@"\bband-bottom\b"));
        await Assertions.Expect(player.Locator(".layer.visible")).ToHaveCSSAsync("bottom", new Regex(@"^[1-9]"));
        await player.WaitForTimeoutAsync(1500);
        await RunningLinkivi.CaptureAsync(player, "player-widgets");

        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Switch, new() { Name = "« Texte défilant » sur cet écran" })).ToBeCheckedAsync();
        await Assertions.Expect(dialog.Locator(".preview-stage .wd-band-bottom")).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "ecrans-fenetre-widgets");
        await dialog.Locator("label.switch", new() { HasText = "Texte défilant" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page.Locator(".screen-pending")).ToHaveTextAsync("À publier");
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");
        await Assertions.Expect(player.Locator(".widgets .wd-band")).ToHaveCountAsync(0);
        await Assertions.Expect(player.Locator(".widgets .wd-corner")).ToHaveCountAsync(1);
        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Switch, new() { Name = "« Texte défilant » sur cet écran" })).Not.ToBeCheckedAsync();

        await page.GotoAsync("/settings/widgets");
        await page.GetByRole(AriaRole.Switch, new() { Name = "« Date et heure » sur les écrans" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("« Date et heure » est coupé.");
        await page.GotoAsync("/screens");
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");
        await Assertions.Expect(player.Locator(".widgets > *")).ToHaveCountAsync(0);

        await page.SetViewportSizeAsync(375, 760);
        await page.GotoAsync("/settings/widgets");
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        await page.GotoAsync("/settings/widgets?add=true");
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        await RunningLinkivi.CaptureAsync(page, "widgets-store-telephone");
        await page.GotoAsync("/settings/widgets?new=message");
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        await RunningLinkivi.CaptureAsync(page, "widgets-message-telephone");
    }
}
