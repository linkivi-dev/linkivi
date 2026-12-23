using System.Text.RegularExpressions;
using Linkivi.Feeds;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>
/// The Flux RSS element of the composer (compositions.md, rules 11 bis and 11 ter): added from the « Dynamique » tab, its feed checked,
/// its real articles on the page, then on the screen.
/// </summary>
[Trait("Category", "E2E")]
public class CompositionRssTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task A_feed_element_shows_its_articles_in_the_composer_then_on_the_screen()
    {
        var player = await linkivi.NewPageAsync("fr-CH");
        await player.SetViewportSizeAsync(1280, 720);
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));

        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await CompositionTests.NewPlaylistAsync(page, "Accueil");
        await page.Locator("#apps").GetByRole(AriaRole.Link, new() { Name = "Ajouter : Composition" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog).GetByTestId("new-composition").ClickAsync();
        await page.GetByRole(AriaRole.Dialog, new() { Name = "Nouvelle composition" }).GetByRole(AriaRole.Button, new() { Name = "Page vide" }).ClickAsync();

        var composer = page.Locator(".ce");
        await composer.Locator(".ce-rail").GetByRole(AriaRole.Button, new() { Name = "Dynamique" }).ClickAsync();
        await composer.Locator("[data-add=rss]").ClickAsync();
        var side = composer.Locator(".ce-side");
        await Assertions.Expect(composer.Locator(".cx-rss")).ToHaveCountAsync(1);
        await side.GetByLabel("Adresse du flux").FillAsync("https://demo.linkivi.test/page.html");
        await side.GetByLabel("Adresse du flux").PressAsync("Enter");
        await Assertions.Expect(side.Locator(".ce-feed-err")).ToContainTextAsync("Ce lien n’est pas un flux RSS.");
        await Assertions.Expect(composer.Locator(".cx-rss")).ToContainTextAsync("Flux à vérifier");
        await RunningLinkivi.CaptureAsync(page, "composition-flux-rss-a-verifier");

        await side.GetByLabel("Adresse du flux").FillAsync(FakeFeedSource.Demo);
        await side.GetByLabel("Adresse du flux").PressAsync("Enter");
        await Assertions.Expect(side.Locator("[data-feed-found]")).ToContainTextAsync("Horizon SA — Actualités · 5 articles");
        await Assertions.Expect(composer.Locator(".cx-rss")).ToContainTextAsync("Nouveau site de Genève ouvert au public");
        await RunningLinkivi.CaptureAsync(page, "composition-flux-rss");

        await side.GetByRole(AriaRole.Button, new() { Name = "Un article à la fois" }).ClickAsync();
        await Assertions.Expect(side.GetByLabel("Durée", new() { Exact = true })).ToBeVisibleAsync();
        await side.GetByRole(AriaRole.Button, new() { Name = "Remplir la page" }).ClickAsync();
        await Assertions.Expect(composer.Locator(".cx-rss")).ToContainTextAsync("Nouveau site de Genève ouvert au public");
        await RunningLinkivi.CaptureAsync(page, "composition-flux-rss-pleine-page");
        await composer.GetByRole(AriaRole.Button, new() { Name = "Terminé" }).ClickAsync();
        await Assertions.Expect(page.Locator(".content-row")).ToContainTextAsync("Composition 1");

        await page.GotoAsync("/screens");
        await page.GetByRole(AriaRole.Link, new() { Name = "Connecter un écran" }).First.ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync("Accueil 1");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await page.Locator(".connected-modal").GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();
        await AccountJourneys.ChooseAsync(dialog, "Liste diffusée", "Accueil");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");

        var shown = player.Locator(".page-layer.visible .cx-rss");
        await Assertions.Expect(shown).ToContainTextAsync("Nouveau site de Genève ouvert au public", new() { Timeout = 20_000 });
        await Assertions.Expect(player.Locator(".boot-screen")).ToHaveCountAsync(0);
        await player.WaitForTimeoutAsync(1000);
        await RunningLinkivi.CaptureAsync(player, "player-composition-flux-rss");
    }
}
