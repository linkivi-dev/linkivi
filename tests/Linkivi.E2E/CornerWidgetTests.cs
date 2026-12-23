using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>
/// The QR code and the countdown (applications.md, rules 78 to 84; compositions.md, rule 11 quinquies): the countdown added from
/// « Dynamique » in a composition, both widgets turned on in Réglages, set in a corner of a screen, and counted by the web player.
/// </summary>
[Trait("Category", "E2E")]
public class CornerWidgetTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task A_countdown_in_a_composition_and_the_QR_code_and_countdown_widgets_reach_the_screen()
    {
        var player = await linkivi.NewPageAsync("fr-CH");
        await player.SetViewportSizeAsync(1280, 720);
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));

        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        var dialog = page.GetByRole(AriaRole.Dialog);
        await CompositionTests.NewPlaylistAsync(page, "Accueil");
        await page.Locator("#apps").GetByRole(AriaRole.Link, new() { Name = "Ajouter : Composition" }).ClickAsync();
        await dialog.GetByTestId("new-composition").ClickAsync();
        await page.GetByRole(AriaRole.Dialog, new() { Name = "Nouvelle composition" }).GetByRole(AriaRole.Button, new() { Name = "Page vide" }).ClickAsync();
        var composer = page.Locator(".ce");
        await composer.Locator(".ce-rail").GetByRole(AriaRole.Button, new() { Name = "Dynamique" }).ClickAsync();
        await composer.Locator("[data-add=countdown]").ClickAsync();
        var element = composer.Locator(".cx-countdown");
        await Assertions.Expect(element).ToContainTextAsync("0j 00h 00min");
        var side = composer.Locator(".ce-side");
        await side.GetByRole(AriaRole.Textbox, new() { Name = "Titre" }).FillAsync("Ouverture du Siège");
        await side.GetByRole(AriaRole.Textbox, new() { Name = "Titre" }).PressAsync("Tab");
        await side.GetByLabel("Date et heure").FillAsync("2099-03-01T09:00");
        await side.GetByLabel("Date et heure").PressAsync("Tab");
        await side.GetByRole(AriaRole.Button, new() { Name = "J-12" }).ClickAsync();
        await Assertions.Expect(element).ToContainTextAsync("Ouverture du Siège");
        await Assertions.Expect(element).ToContainTextAsync(new Regex(@"J-\d+"));
        await RunningLinkivi.CaptureAsync(page, "composition-compte-a-rebours");
        await composer.GetByRole(AriaRole.Button, new() { Name = "Terminé" }).ClickAsync();
        await Assertions.Expect(page.Locator(".content-row")).ToContainTextAsync("Composition");

        await page.GotoAsync("/screens?connect=true");
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync("Accueil 1");
        await AccountJourneys.ChooseAsync(dialog, "Liste diffusée", "Accueil");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();

        await page.GotoAsync("/settings/widgets");
        await page.GetByRole(AriaRole.Switch, new() { Name = "« QR code » pour l’entreprise" }).ClickAsync();
        await page.GetByRole(AriaRole.Switch, new() { Name = "« Compte à rebours » pour l’entreprise" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-group=on] .app-row")).ToHaveCountAsync(2);
        await RunningLinkivi.CaptureAsync(page, "widgets-actifs-inactifs");

        await page.GotoAsync("/screens");
        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();
        await dialog.Locator("label[for=screen-tab-widgets]").ClickAsync();
        await dialog.Locator(".wg-item[data-kind=QrCode] label.switch").ClickAsync();
        var qr = dialog.Locator(".wd-layer > [data-wd=qrcode]");
        await Assertions.Expect(qr).ToHaveClassAsync(new Regex(@"\bwd-top-right\b"));
        await Assertions.Expect(qr.Locator(".wd-qr")).ToHaveClassAsync(new Regex(@"\bis-broken\b"));
        await Assertions.Expect(dialog.Locator("[data-slots=QrCode] .wd-slot[data-place=BandTop]")).ToHaveClassAsync(new Regex(@"\bis-unfit\b"));
        await dialog.GetByLabel("Lien", new() { Exact = true }).FillAsync("https://horizon-sa.ch/visite");
        await dialog.GetByLabel("Texte sous le QR code").FillAsync("Scannez-moi");
        await Assertions.Expect(qr.Locator(".wd-qr")).Not.ToHaveClassAsync(new Regex(@"\bis-broken\b"));
        await Assertions.Expect(qr.Locator(".wd-qr-text")).ToHaveTextAsync("Scannez-moi");
        await Assertions.Expect(dialog.Locator("[data-slots=QrCode]")).ToBeVisibleAsync();
        await qr.DragToAsync(dialog.Locator("[data-slots=QrCode] .wd-slot[data-place=BottomRight]"));
        await Assertions.Expect(qr).ToHaveClassAsync(new Regex(@"\bwd-bottom-right\b"));
        await dialog.Locator("[data-bar=QrCode] .wd-bar-size").GetByText("L", new() { Exact = true }).ClickAsync();
        await Assertions.Expect(qr).ToHaveClassAsync(new Regex(@"\bwd-large\b"));
        await Assertions.Expect(dialog.Locator("[data-bar=QrCode] .wd-bar-align")).ToBeHiddenAsync();
        await dialog.Locator(".wg-item[data-kind=Countdown] label.switch").ClickAsync();
        await dialog.GetByLabel("Titre", new() { Exact = true }).FillAsync("Ouverture du Siège");
        await dialog.GetByLabel("Date et heure").FillAsync("2099-03-01T09:00");
        await Assertions.Expect(dialog.GetByLabel("Texte après la date")).ToBeHiddenAsync();
        var count = dialog.Locator(".wd-layer > [data-wd=countdown]");
        await Assertions.Expect(count).ToHaveClassAsync(new Regex(@"\bwd-top-left\b"));
        await Assertions.Expect(count.Locator(".wd-cd-value")).ToContainTextAsync(new Regex(@"^\d+j \d{2}h \d{2}min$"));
        await count.DragToAsync(dialog.Locator("[data-slots=Countdown] .wd-slot[data-place=BandBottom]"));
        await Assertions.Expect(count).ToHaveClassAsync(new Regex(@"\bwd-band-bottom\b"));
        await Assertions.Expect(dialog.Locator("[data-bar=Countdown] .wd-bar-size")).ToBeHiddenAsync();
        await dialog.Locator("[data-bar=Countdown] .wd-bar-align").GetByText("Centre", new() { Exact = true }).ClickAsync();
        await Assertions.Expect(count).ToHaveClassAsync(new Regex(@"\bwd-align-center\b"));
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await RunningLinkivi.CaptureAsync(page, "ecran-widgets-qr-compte-a-rebours");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page.Locator(".screen-pending")).ToHaveTextAsync("À publier");
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");

        await Assertions.Expect(player.Locator(".widgets .wd-bottom-right.wd-large .wd-qr svg")).ToHaveCountAsync(1);
        await Assertions.Expect(player.Locator(".widgets .wd-bottom-right .wd-qr-text")).ToHaveTextAsync("Scannez-moi");
        await Assertions.Expect(player.Locator(".widgets .wd-band-bottom.wd-align-center .wd-cd-value")).ToContainTextAsync(new Regex(@"^\d+j \d{2}h \d{2}min$"));
        await Assertions.Expect(player.Locator(".page-layer.visible .cx-countdown")).ToContainTextAsync(new Regex(@"J-\d+"));
        await player.WaitForTimeoutAsync(1000);
        await RunningLinkivi.CaptureAsync(player, "player-qr-compte-a-rebours");
    }
}
