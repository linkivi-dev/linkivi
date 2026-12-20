using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>
/// P15 of medias.md: the tab « Canva » of the page Médias (rules 17 to 23; maquette medias-comptes-connectes.html), a folder, the viewer of
/// a design, « Ajouter à une liste… », then the card says the list.
/// </summary>
[Trait("Category", "E2E")]
[Collection(IntegrationJourneys.Collection)]
public class CanvaMediaTabTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task A_design_is_seen_in_the_Canva_tab_of_the_media_page_then_added_to_a_list()
    {
        await IntegrationJourneys.PlugCanvaAsync(linkivi);
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await CanvaJourneys.InstallAndConnectAsync(page);
        await page.GotoAsync("/playlists");
        await page.GetByRole(AriaRole.Link, new() { Name = "Nouvelle liste" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog).GetByLabel("Nom").FillAsync("Bienvenue");
        await page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Bienvenue" })).ToBeVisibleAsync();

        await page.GotoAsync("/media");
        var tabs = page.GetByRole(AriaRole.Navigation, new() { Name = "Origine des médias" });
        await tabs.GetByRole(AriaRole.Link, new() { Name = "Canva" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/media/canva$"));
        await Assertions.Expect(page.Locator("[data-canva-path]")).ToHaveTextAsync("Tous les projets");
        await page.Locator("[data-canva-folder]", new() { HasText = "Communication" }).Locator(".folder-open").ClickAsync();
        var card = page.Locator("[data-canva-design='fake-safety']");
        await Assertions.Expect(card).ToContainTextAsync("Dans aucune liste");
        await RunningLinkivi.CaptureAsync(page, "medias-canva");
        await AccountMenuIsOnTopAsync(page);

        await card.Locator(".media-open").ClickAsync();
        var viewer = page.GetByRole(AriaRole.Dialog, new() { Name = "Consignes de sécurité" });
        await Assertions.Expect(viewer).ToContainTextAsync("Première page · 3 pages en tout");
        await Assertions.Expect(viewer.GetByRole(AriaRole.Link, new() { Name = "Modifier dans Canva" })).ToHaveAttributeAsync("target", "_blank");
        await RunningLinkivi.CaptureAsync(page, "medias-canva-visionneuse");
        await viewer.GetByRole(AriaRole.Link, new() { Name = "Ajouter à une liste…" }).ClickAsync();

        var add = page.GetByRole(AriaRole.Dialog, new() { Name = "Ajouter « Consignes de sécurité » à une liste" });
        await add.GetByRole(AriaRole.Combobox, new() { Name = "Liste" }).And(add.Locator(".select-button")).ClickAsync();
        await add.GetByRole(AriaRole.Option, new() { Name = "Bienvenue", Exact = true }).ClickAsync();
        await add.Locator(".canva-mode-card", new() { HasText = "Image fixe" }).ClickAsync();
        await RunningLinkivi.CaptureAsync(page, "medias-canva-ajouter");
        await add.GetByRole(AriaRole.Button, new() { Name = "Ajouter" }).ClickAsync();

        var preparation = page.GetByRole(AriaRole.Dialog);
        await Assertions.Expect(preparation).ToContainTextAsync("« Consignes de sécurité » est prêt", new() { Timeout = 15000 });
        await preparation.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();
        await page.GotoAsync("/media/canva?folder=fake-folder-communication");
        await Assertions.Expect(page.Locator("[data-canva-design='fake-safety']")).ToContainTextAsync("Dans 1 liste");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        await RunningLinkivi.CaptureAsync(page, "medias-canva-sombre");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });
        await page.SetViewportSizeAsync(390, 844);
        await RunningLinkivi.CaptureAsync(page, "medias-canva-telephone");
    }

    /// <summary>The account menu, opened at the bottom of the side menu, stays above the cards it overlaps (shell.css, « .side-nav »).</summary>
    private static async Task AccountMenuIsOnTopAsync(IPage page)
    {
        await page.SetViewportSizeAsync(1440, 760);
        await page.Locator(".side-nav .account-menu > summary").ClickAsync();
        var menu = page.Locator(".side-nav .account-menu > .menu");
        await Assertions.Expect(menu).ToBeVisibleAsync();
        var box = (await menu.BoundingBoxAsync())!;
        var onTop = await page.EvaluateAsync<bool>(
            "p => !!document.elementFromPoint(p.x, p.y)?.closest('.account-menu')", new { x = (double)(box.X + box.Width - 6), y = (double)(box.Y + 12) });
        Assert.True(onTop, "The account menu is under the page.");
        await page.Locator(".side-nav .account-menu > summary").ClickAsync();
        await page.SetViewportSizeAsync(1440, 900);
    }
}
